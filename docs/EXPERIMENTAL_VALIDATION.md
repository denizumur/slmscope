\# Experimental Validation



\## Objective



Evaluate whether SLMScope's hypothetical startup timing model

can approximate the observed startup duration of a modified

QNX SLM-managed application.



\## Environment



\- QNX OS 8.0.0

\- x86\_64 architecture

\- Oracle VirtualBox 7.2.22

\- 4 virtual CPUs

\- 2 GB RAM

\- QNX GCC 12.2.0 cross-compiler

\- Native C service simulator

\- CLOCK\_MONOTONIC timestamps

\- .NET 10 host-side analysis



\## Methodology



Three native application simulators were launched by an

isolated QNX System Launch and Monitor instance.



The dependency graph was:



Database -> Backend -> Frontend



The original system SLM configuration was not modified.



The baseline experiment used simulated initialization delays

of 1500 ms, 800 ms and 200 ms.



Before performing the second experiment, SLMScope predicted

the outcome of changing the database initialization duration

to 1000 ms.



The prediction was committed to Git before the validation run.



Prediction commit: `e66ad80`



Prediction file:

`experiments/what-if-prediction-001.json`



The validation experiment used simulated initialization delays

of 1000 ms, 800 ms and 200 ms.



\## Results



| Metric | Baseline observed | Predicted | Validation observed |

|---|---:|---:|---:|

| Database initialization | 1501.408 ms | 1000.000 ms | 1005.432 ms |

| Backend initialization | 820.145 ms | 820.145 ms | 802.558 ms |

| Frontend initialization | 200.687 ms | 200.687 ms | 206.717 ms |

| Database to backend gap | 126.876 ms | 126.876 ms | 39.514 ms |

| Backend to frontend gap | 21.125 ms | 21.125 ms | 30.209 ms |

| Total makespan | 2670.241 ms | 2168.833 ms | 2084.430 ms |



\## Prediction Error



\- Absolute prediction error: 84.404 ms

\- Absolute percentage error: 4.05%

\- Predicted reduction: 18.78%

\- Observed reduction: 21.94%



The absolute percentage error is calculated relative to

the validation observation.



\## Interpretation



The model predicted a reduction in the application startup

makespan, and the validation experiment exhibited a reduction

in the same direction.



The prediction exceeded the observed validation duration

by approximately 84.404 ms.



The observed prerequisite gaps changed between experiments.

Other initialization durations also varied.



These differences illustrate the limitations of a model

that assumes constant initialization durations and gaps.



\## Reproduce the baseline analysis



```shell

dotnet run --project src/SlmScope.Cli -- analyze evidence/slm-managed-001/slm.cfg --events evidence/slm-managed-001/runtime-events.jsonl --what-if database=1000

```



\## Reproduce the validation analysis



```shell

dotnet run --project src/SlmScope.Cli -- analyze evidence/slm-managed-002/slm.cfg --events evidence/slm-managed-002/runtime-events.jsonl

```



Both analyses can be replayed without installing QNX.



\## Limitations



\- Only one baseline and one validation run were compared.

\- The experiments were performed in a virtual machine.

\- A shared boot session was not established.

\- Scheduling variability and resource contention were not controlled.

\- The measured readiness events represent simulated application readiness.

\- Exact SLM activation timestamps were not measured.

\- The result does not establish general model accuracy.

\- The experiments do not establish real-time performance guarantees.



\## Conclusion



SLMScope successfully analyzed actual QNX SLM-managed

application lifecycle measurements and produced a

hypothetical timing prediction before a validation experiment.



The observed absolute percentage error was 4.05%

for this particular experimental comparison.



Additional repeated measurements are necessary to assess

the model's general predictive accuracy.

