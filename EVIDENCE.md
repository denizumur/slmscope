# QNX Integration Evidence

This document maps SLMScope's QNX integration claims to the
source code, configuration files, and recorded runtime measurements.

## Evidence map

| Claim | Repository evidence |
|---|---|
| Native C instrumentation | `native/probe/clock_probe.c` |
| Native lifecycle events | `native/svcsim/svcsim.c` |
| SLM configuration support | `src/SlmScope.Core/Parsing/SlmConfigurationParser.cs` |
| Dependency analysis | `src/SlmScope.Core/Analysis/SlmGraphAnalyzer.cs` |
| Runtime event parsing | `src/SlmScope.Core/Runtime/RuntimeEvidenceParser.cs` |
| Readiness evaluation | `src/SlmScope.Core/Analysis/ReadinessAnalyzer.cs` |
| Observed timing analysis | `src/SlmScope.Core/Analysis/ObservedTimingAnalyzer.cs` |
| What-if simulation | `src/SlmScope.Core/Analysis/WhatIfAnalyzer.cs` |
| SLM experiment template | `experiments/slm-managed-demo.xml` |
| Baseline QNX experiment | `evidence/slm-managed-001/` |
| Recorded prediction | `experiments/what-if-prediction-001.json` |
| Validation QNX experiment | `evidence/slm-managed-002/` |
| Experimental comparison | `docs/EXPERIMENTAL_VALIDATION.md` |
| Evidence integrity verification | `scripts/verify-evidence.ps1` |

## Development environment

The experiments were performed using:

\- Windows 11 host.
\- QNX SDP 8.0.
\- QNX OS 8.0.0, x86_64.
\- QNX qcc cross-compiler, GCC 12.2.0.
\- Oracle VirtualBox 7.2.22.
\- Four virtual CPUs.
\- 2048 MB RAM.

The virtual machine used a QNX image generated with
SLM support enabled.

## Replaying recorded evidence

Recorded evidence can be analyzed without installing QNX.

From the repository root:

```shell
dotnet run --project src/SlmScope.Cli -- analyze evidence/slm-managed-001/slm.cfg --events evidence/slm-managed-001/runtime-events.jsonl --what-if database=1000
```

Expected major results:

\- Observed makespan: approximately 2670.241 ms.
\- Satisfied readiness constraints: 2.
\- Predicted makespan: approximately 2168.833 ms.

To replay the validation experiment:

```shell
dotnet run --project src/SlmScope.Cli -- analyze evidence/slm-managed-002/slm.cfg --events evidence/slm-managed-002/runtime-events.jsonl
```

Expected observed makespan: approximately 2084.430 ms.

## Native source compilation

To rebuild the native programs, obtain your own QNX SDP 8.0
license and install the SDK.

Initialize the QNX development environment using the environment
script supplied with your SDK.

The following examples use a Windows host.

Create a local output directory if necessary.

```cmd
mkdir artifacts
```

Compile the timing probe:

```cmd
qcc -Vgcc_ntox86_64 -Wall -Wextra native\\probe\\clock_probe.c -o artifacts\\clock_probe
```

Compile the service simulator:

```cmd
qcc -Vgcc_ntox86_64 -Wall -Wextra native\\svcsim\\svcsim.c -o artifacts\\svcsim
```

The binaries target QNX x86_64, not Windows.

Transfer the compiled programs to your own QNX test environment
using your normal authenticated development connection.

The timing probe provides a basic verification of monotonic
time measurement.

The service simulator accepts:

```text
svcsim <component-name> <delay-ms> <run-id>
```

It emits JSON Lines events for application start and simulated
application readiness.

## Reproducing the SLM experiments

Use a dedicated QNX development virtual machine.

The original experiments used the QNX `mkqnximage` utility
with the following image options:

```text
\--type=vbox --arch=x86_64 --cpu=4 --ram=2G --slm=yes
```

The recorded SLM configurations are available in:

\- `evidence/slm-managed-001/slm.cfg`
\- `evidence/slm-managed-002/slm.cfg`

An experiment template is also available in:

\- `experiments/slm-managed-demo.xml`

For a new experiment:

1\. Prepare a fresh experiment directory on your test target.
2\. Transfer your compiled service simulator into that directory.
3\. Adapt the template's executable and output paths to your target.
4\. Set the component user to an appropriate normal test user.
5\. Replace the run ID placeholder with a newly generated UUID.
6\. Use a separate SLM control path for the isolated experiment.
7\. Launch only the experimental components.
8\. Confirm the configured components using the authorized
   QNX SLM administration interface.
9\. Collect the three generated JSONL output files.
10\. Analyze the collected events with SLMScope.

The baseline simulator delays were 1500, 800, and 200 ms.
The validation experiment changed the database delay to 1000 ms.

Both experiments used `wait="exits"` with expected exit code 0.

Each simulator reports readiness before returning successfully.

The original system SLM configuration was not modified.

Consult the official QNX documentation for target setup,
SLM administration, command options, and lifecycle semantics.

Administrative SLM commands should only be executed by an
authorized user in an appropriate test environment.

## Evidence integrity

Each recorded bundle contains:

\- SLM configuration.
\- Raw JSONL runtime events.
\- Generated analysis JSON.
\- Experiment manifest.
\- SHA-256 checksum list.

Verify these files using the repository's evidence verification
script before comparing or replaying the recorded results.

Git attributes preserve evidence file bytes across checkouts.

## Historical report versions

The archived analysis JSON files contain the tool version
that generated them when the experiments were performed.

Replaying the same evidence with a newer SLMScope version
produces a new report without changing the archived measurements.

## Prediction traceability

The what-if prediction was committed before the validation run.

Prediction commit:

`e66ad80`

Prediction file:

`experiments/what-if-prediction-001.json`

The validation experiment is documented in:

`docs/EXPERIMENTAL_VALIDATION.md`

## Additional QNX observations

A QNX-generated system configuration containing 19 components
and 19 dependencies was analyzed during development.

Selected dependency relationships were manually compared
against QNX SLM query results.

This was a static analysis and a limited manual cross-check,
not a complete lifecycle examination of the operating system.

The two controlled runtime experiments used three native
application simulators.

## Evidence boundaries

The recorded experiments demonstrate actual QNX execution
and host-side analysis of application lifecycle measurements.

They do not establish:

\- Exact SLM activation timestamps.
\- Cryptographic authenticity of runtime events.
\- General prediction accuracy.
\- Physical hardware performance.
\- Production application readiness behavior.
\- Hard real-time performance guarantees.

Readiness violation handling is covered by synthetic unit tests.
The two recorded QNX SLM experiments both satisfied their
application readiness constraints.

## Additional QNX pathname experiment

A third controlled QNX SLM experiment used a native readiness marker and the pathname wait mode.

| Metric | Result |
|---|---:|
| Provider initialization | 1503.520 ms |
| Consumer initialization | 201.609 ms |
| Observed prerequisite gap | 47.353 ms |
| Observed makespan | 1752.482 ms |
| Satisfied readiness constraints | 1 |

Explore the interactive report:

https://denizumur.github.io/slmscope/demo/pathname.html

Recorded evidence:

- `native/readiness/readiness_probe.c`
- `experiments/readiness-pathname-demo.xml`
- `evidence/readiness-pathname-001/`

The provider used a bounded process lifetime. SLM reported an unexpected termination after the readiness observation. This experiment does not establish exact SLM activation timestamps or hard real-time guarantees.

The separate readiness mismatch and incomplete evidence demonstrations use explicitly labeled synthetic fixtures.
