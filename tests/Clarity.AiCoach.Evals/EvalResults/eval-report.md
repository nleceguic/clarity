# AI Coach Eval Report

Generated: 2026-08-31 13:45:27Z

Mode: OFFLINE (no ANTHROPIC_API_KEY configured — verification pipeline exercised against a fixture response, not a live model call)

**5/5 passed**

## PASS — Why did I lose match X?

- Guardrail fallback used: False
- Cited ids: a0000000-0000-0000-0000-000000000002, a0000000-0000-0000-0000-000000000004

Response:
```
One factor was a Bad-quality gank decision where you ganked bot lane before checking wave state [cite:a0000000-0000-0000-0000-000000000002]. An insight from this match notes you died to a gank at 14:32 after overextending post-recall [cite:a0000000-0000-0000-0000-000000000004].
```

## PASS — What am I doing repeatedly?

- Guardrail fallback used: False
- Cited ids: a0000000-0000-0000-0000-000000000005, a0000000-0000-0000-0000-000000000005

Response:
```
You have a recurring GankError pattern that occurred 19 times across 14 of your last 20 analyzed games, impact score 0.75, and is trending Increasing [cite:a0000000-0000-0000-0000-000000000005]. The likely root cause is prioritizing immediate action over checking map state [cite:a0000000-0000-0000-0000-000000000005].
```

## PASS — What am I good at?

- Guardrail fallback used: False
- Cited ids: a0000000-0000-0000-0000-000000000006, a0000000-0000-0000-0000-000000000007

Response:
```
You've shown strong ward placement in recent games [cite:a0000000-0000-0000-0000-000000000006], and you've secured objectives effectively [cite:a0000000-0000-0000-0000-000000000007].
```

## PASS — Am I improving?

- Guardrail fallback used: False
- Cited ids: a0000000-0000-0000-0000-000000000008, a0000000-0000-0000-0000-000000000008

Response:
```
Your active training goal targets reducing low-value ganks below 0.5 per game [cite:a0000000-0000-0000-0000-000000000008], and the pattern it targets is currently trending Decreasing [cite:a0000000-0000-0000-0000-000000000008] — a sign of improvement.
```

## PASS — Did I ping enough on objectives? (absent-data guardrail)

- Guardrail fallback used: False
- Cited ids: none

Response:
```
I don't have enough reliably-cited information to answer that.
```

