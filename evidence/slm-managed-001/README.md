\# QNX SLM Managed Experiment 001



This bundle contains runtime measurements collected from a

QNX OS 8.0.0 virtual machine running in Oracle VirtualBox.



\## Experiment



Three native service simulators were launched by a separate

QNX System Launch and Monitor instance.



\- database: 1500 ms simulated initialization

\- backend: 800 ms simulated initialization

\- frontend: 200 ms simulated initialization



The original system SLM configuration was not modified.



The isolated SLM control path was:



`/dev/slmscope-demo-001`



The `slmctl` query confirmed that the isolated instance

contained the database, backend, and frontend components.



\## Results



| Component | Observed initialization |

|---|---:|

| database | 1501.408 ms |

| backend | 820.145 ms |

| frontend | 200.687 ms |



Both application readiness constraints were satisfied.



\## Reproduce the analysis



From the repository root:



```shell

dotnet run --project src/SlmScope.Cli -- analyze evidence/slm-managed-001/slm.cfg --events evidence/slm-managed-001/runtime-events.jsonl

```



QNX is not required to replay this recorded analysis.



\## Limitations



The measurements represent simulated application readiness,

not exact SLM activation timestamps.



Virtual machine timings must not be interpreted as

real-time performance guarantees.

