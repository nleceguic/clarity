# Pendiente

## Backfill de conocimiento en decisiones (B1)

**Estado:** pendiente. Ejecutado el 2026-12-14 en el VPS de desarrollo sin nada que rellenar: la única
partida es la del seed de los E2E y no tiene JSON crudo.

### Qué es

Desde B1 (PR #3), cada decisión de `GET /api/v1/matches/{id}/decisions` trae un `knowledgeSnapshot`:
lo que el jugador podía saber en el timestamp exacto de esa decisión (jungla enemigo, sus hechizos,
observaciones). Ese snapshot se lee de `analysis.player_knowledge_states`, que desde B1 guarda filas
también en los timestamps de decisión, no solo en los de cada minuto.

Las partidas analizadas **antes** de B1 no tienen esas filas, así que sus decisiones devuelven
`isAvailable: false` (`unavailableReason: "NoKnowledgeStatesPersisted"`). El backfill las rellena.

Reanalizar esas partidas no sirve: el pipeline no toca a un participante que ya tiene filas de
conocimiento o decisiones (PR #7), así que no las rellena.

### Qué hace

`DecisionKnowledgeBackfillJob` (Worker, PR #4):

1. Busca decisiones sin filas de conocimiento en su timestamp.
2. Reconstruye la línea temporal desde el JSON crudo de la partida, igual que el pipeline.
3. Ejecuta el motor de conocimiento en esos timestamps e inserta **solo** filas de conocimiento.

No toca decisiones, errores ni strengths. Es idempotente: una segunda ejecución no encuentra huecos.
Las partidas sin JSON crudo se saltan y siguen con `isAvailable: false`.

### Cuándo ejecutarlo

En cualquier entorno con partidas reales analizadas antes de B1. Hoy no hay ninguno conocido: el
workflow `deploy.yml` nunca se ha ejecutado. Las partidas que se ingieran a partir de ahora ya guardan
el conocimiento y no lo necesitan.

### Cómo ejecutarlo

Con la PR #5 mergeada (el compose pasa el flag al Worker):

1. En el `infrastructure/.env` del servidor: `KNOWLEDGE_BACKFILL_ON_STARTUP=true`.
2. Recrear el Worker: `docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d worker`
   (o el workflow Deploy).
3. Buscar en los logs del Worker la línea `Knowledge backfill done` con el resumen (huecos encontrados,
   partidas rellenadas, filas insertadas, partidas sin JSON crudo, fallos).
4. Volver a poner `KNOWLEDGE_BACKFILL_ON_STARTUP=false` (opcional: repetirlo solo cuesta una consulta).

Sin la PR #5, con un contenedor temporal que no toca el Worker en marcha:

```bash
cd infrastructure
docker compose run -d --rm --name clarity-knowledge-backfill \
  -e KnowledgeBackfill__RunOnStartup=true worker
docker logs -f clarity-knowledge-backfill   # esperar "Knowledge backfill done"
docker stop clarity-knowledge-backfill
```

Comprobar antes cuántas decisiones faltan:

```sql
select count(*) from analysis.decision_points d
where not exists (
  select 1 from analysis.player_knowledge_states k
  where k.participant_id = d.participant_id and k.timestamp_ms = d.timestamp_ms);
```

## Seguimiento de B2

**Estado:** resuelto en la rama `feat/b2-followups`, salvo la medición de umbrales.

- Reanálisis por versión: hecho. Cambiar la versión de un motor deja pendientes todas las partidas
  analizadas; el job horario o la siguiente sincronización las reanaliza y guarda las filas nuevas junto
  a las viejas. Las lecturas sirven solo la versión más reciente.
- `RegionClassifier`: la diagonal de mid es `MID_LANE` y las bases `BASE`. Cambian tres entradas de los
  goldens (explicadas en el commit). La entrada de 10:00 de `decision-report-gank.golden.json` no
  cambia: Lee Sin está justo en el borde del corredor de mid (|x − y| = 1500), es un caso frontera.
- `CountergankDetector`: detecta también contraganks que acaban con la muerte del jungla o sin kills.
- `PatternEngine`: el impacto ya no se pondera por confianza; la confianza va aparte.

### Pendiente

- Medir los umbrales de B2 (y los de los contraganks nuevos) contra partidas reales cuando las haya.

## Seguimiento de B3

**Estado:** resuelto en la rama `feat/b3-followups`, salvo las migraciones en otros entornos.

- UI de progreso, intervalo de sondeo de Hangfire (2 s), código propio para la clave de Riot rechazada,
  locks consultivos contra las carreras y limitador en el linking: hechos.

### Migraciones en otros entornos

Solo están aplicadas en el stack local de desarrollo. En cualquier otro entorno hay que aplicarlas
(`dotnet ef database update --project src/Clarity.Persistence`) **antes** de desplegar la api y el worker:

- `AddAnalysisRuns` (B3): sin ella el ingest, el link y `POST /analysis/run` fallan con `42P01`.
- `AddPatternConfidence` y `AddParticipantAnalyses` (seguimiento de B2): sin ellas fallan los patrones y
  el análisis.

Las tres solo añaden columnas o tablas.

### A tener en cuenta al desplegar

- El primer job horario tras desplegar `AddParticipantAnalyses` revisa una vez todas las partidas
  guardadas (ningún participante tiene aún el registro de versiones). Con las versiones de motor nuevas
  de B2 además las reanaliza.
- El presupuesto de la clave de Riot se reparte entre worker (16/1 s y 90/120 s) y api (4/1 s y
  10/120 s). Con una clave de producción hay que subir ambos con `RateLimiter:*`.
- La UI de progreso pierde la ejecución si se recarga la página; pulsar "Sincronizar ahora" la recupera
  (la api devuelve la ejecución activa).
