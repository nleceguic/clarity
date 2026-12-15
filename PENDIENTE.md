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

## Ganks sin kill en partidas ya analizadas (B2)

**Estado:** pendiente, sin efecto hoy. No hay ningún entorno con partidas reales analizadas: `deploy.yml`
nunca se ha ejecutado y la única partida local es la del seed de los E2E, sin JSON crudo.

### Qué es

Desde B2 (PR #10), `GankDetector` también registra ganks que no acaban en una kill del jungla: cuando
muere el jungla (`ObserverDeath`), cuando muere un laner aliado (`AllyDeath`) y cuando hay combate sin
kill (`Presence`). `DecisionPointDetector` pasa a 1.1.0 y `GameStateReconstructor` a 1.1.0.

Las partidas analizadas **antes** de B2 no tienen esos ganks. El pipeline no vuelve a detectar
decisiones de un participante que ya las tiene (PR #7), sea cual sea su `engine_version`, así que no
los añade. Hoy no existe ninguna forma de rellenarlos.

### Qué haría falta

Si llega a haber partidas reales analizadas con 1.0.0, un reanálisis por versión: generar las
decisiones de 1.1.0 como filas nuevas junto a las de 1.0.0 (Spec §11: una versión nueva del motor se
guarda aparte, no sobrescribe) y que las lecturas usen la versión más reciente. Antes de construirlo,
comprobar cuántas hay:

```sql
select count(distinct participant_id) from analysis.decision_points
where engine_version = '1.0.0';
```

### Seguimiento fuera de B2

- `CountergankDetector` tiene el mismo sesgo de resultado: solo detecta un contragank si hay una kill
  de represalia.
- `RegionClassifier` etiqueta la diagonal de mid como `RIVER`. Distorsiona el score true-state de
  todo el motor (se ve en la entrada de 10:00 de `decision-report-gank.golden.json`).
- `PatternEngine` pondera el impacto por confianza, así que los ganks inferidos pesan menos que los
  que acaban en kill.
- Los umbrales de B2 se fijaron con fixtures sintéticos. Medirlos contra partidas reales cuando las haya.

## Sincronización asíncrona: seguimiento (B3)

**Estado:** B3 está cerrado (PR #11). Estos puntos quedaron fuera de su alcance.

### Migración en otros entornos

`AddAnalysisRuns` solo está aplicada en el stack local de desarrollo. En cualquier otro entorno hay
que aplicarla (`dotnet ef database update --project src/Clarity.Persistence`) **antes** de desplegar la
api y el worker de B3: sin la tabla `analysis.analysis_runs`, el ingest, el link y `POST /analysis/run`
fallan con `42P01`.

### UI de progreso

`AccountLinkForm` y `LinkedAccountBar` siguen llamando a `api.ingestAccount` y refrescan en cuanto
vuelve el `202`, así que enseñan los datos antes de que termine la ejecución. Falta hacer polling con
`api.getAnalysisRun(runId)` hasta un estado terminal (`Completed`, `PartiallyCompleted`, `Failed`),
mostrar el progreso con los contadores y enseñar `errorSummary`. Tras el link, usar `analysisRunId` de
la respuesta en vez de lanzar un segundo ingest. Los textos nuevos van en `lib/i18n/translations.ts`.

### Mejoras pequeñas

- **Arranque lento:** una ejecución puede pasar hasta ~15 s en `Queued`, por el intervalo de sondeo de
  cola por defecto de Hangfire.PostgreSql. Se baja con `QueuePollInterval` en el `UsePostgreSqlStorage`
  del Worker, a cambio de una consulta a Postgres más frecuente.
- **Clave de Riot inválida:** un 401/403 de Riot acaba como `RiotApiUnavailable` ("inténtalo de nuevo en
  unos minutos"). Un código propio dejaría ver que es un problema de configuración, no una caída.

### Carreras conocidas

- El job horario (`RecurringIngestionScheduler`) analiza fuera de este mecanismo y puede analizar la
  misma partida a la vez que una ejecución. La comprobación de "participante ya analizado" no es
  atómica, así que podría duplicar filas. Ya pasaba antes de B3 entre el endpoint síncrono y el job.
- Dos sincronizaciones de dos cuentas del mismo jugador pueden recalcular su perfil y sus patrones a
  la vez. Si chocan, el paso falla y la ejecución acaba `PartiallyCompleted`.
- Las tres llamadas a Riot de la vinculación de cuentas no pasan por el `TokenBucketLimiter`.
