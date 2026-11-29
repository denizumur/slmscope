# SLMScope

[![CI](https://github.com/denizumur/slmscope/actions/workflows/ci.yml/badge.svg)](https://github.com/denizumur/slmscope/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**[Live interactive demo](https://denizumur.github.io/slmscope/) · [QNX integration evidence](EVIDENCE.md) · [Experimental validation](docs/EXPERIMENTAL_VALIDATION.md)**

Explore recorded QNX startup measurements without installing QNX or .NET.

![SLMScope dashboard showing recorded QNX readiness measurements](docs/screenshots/dashboard-overview.png)

- Three recorded QNX SLM experiments.
- 73 automated tests.
- Windows and Ubuntu CI.
- Standalone interactive HTML reports.


**Understand QNX application startup dependencies, validate observed
readiness, and explore hypothetical timing improvements.**

SLMScope is an open-source host-side developer tool for QNX System
Launch and Monitor (SLM). It combines static dependency analysis,
native runtime measurements, timing analysis, and interactive
offline reporting.

Built for the QNX Global Hackathon 2026.

## Project at a glance

| | |
|---|---|
| Target platform | QNX OS 8.0 |
| Host application | .NET 10 / C# |
| Native instrumentation | C |
| Visualization | HTML, CSS, JavaScript, SVG |
| Automated tests | xUnit |
| Category | Developer Tooling \& Host Tools |
| License | MIT |

## Why SLMScope?

A valid service dependency graph does not necessarily explain when
an application becomes ready or how long its initialization takes.

SLMScope brings configuration and observed application lifecycle
measurements together in a single analysis workflow.

It helps developers answer questions such as:

\- Which components depend on each other?
\- Are there missing references or circular dependencies?
\- Did a dependent component start before its prerequisite
  reported application readiness?
\- How long did initialization take?
\- What is the longest weighted dependency path?
\- How might changing an initialization duration affect the
  modeled startup makespan?

## Features

### Static dependency analysis

\- QNX SLM XML configuration parsing.
\- Duplicate component detection.
\- Missing dependency detection.
\- Circular dependency detection.
\- Deterministic topological ordering.
\- Diagnostics for unrecognized wait modes.
\- Rejection of unsupported structural elements.

### Runtime evidence analysis

\- Native QNX lifecycle events.
\- Monotonic timestamps.
\- Run identity and source metadata consistency checks.
\- Application readiness constraint evaluation.
\- Explicit handling of incomplete or ambiguous measurements.

### Observed timing analysis

\- Relative service startup timeline.
\- Initialization duration.
\- Observed prerequisite gaps.
\- Observed makespan.
\- Longest weighted dependency path.

### What-if analysis

Explore a hypothetical initialization duration change without
modifying the QNX target or its SLM configuration.

The model preserves other observed initialization durations,
root offsets, and prerequisite gap assumptions.

Predictions are clearly separated from observed measurements.

### Interactive offline reports

\- Clickable dependency graph.
\- Observed and predicted timelines.
\- Readiness constraint filters.
\- Configuration diagnostics.
\- Evidence metadata.
\- Standalone HTML export.

No web server, JavaScript framework, external CDN, or cloud
service is required.

## Quick start

### Requirements

\- .NET SDK 10.0.302, as specified in `global.json`.
\- Git.
\- A modern web browser.

QNX is not required to replay the recorded experiments.

After cloning the repository, run these commands from its root.

```shell
dotnet restore
dotnet build --configuration Release -warnaserror
dotnet test --configuration Release --no-build
```

### Run the recorded QNX experiment

```shell
dotnet run --project src/SlmScope.Cli -- analyze evidence/slm-managed-001/slm.cfg --events evidence/slm-managed-001/runtime-events.jsonl --what-if database=1000 --json artifacts/report.json --html artifacts/report.html
```

Open `artifacts/report.html` in your browser.

The report contains embedded analysis data and can be opened
independently of the repository.

On Windows:

```cmd
start "" artifacts\\report.html
```

### Static configuration analysis

```shell
dotnet run --project src/SlmScope.Cli -- analyze samples/demo-slm.xml --html artifacts/static-report.html
```

This sample is intended for offline configuration analysis,
not direct deployment.

### Replay the second experiment

```shell
dotnet run --project src/SlmScope.Cli -- analyze evidence/slm-managed-002/slm.cfg --events evidence/slm-managed-002/runtime-events.jsonl --html artifacts/validation.html
```

## Architecture

```mermaid
flowchart TD
    A["SLM configuration"] --> B["XML parser"]
    B --> C["Dependency graph analyzer"]

    D["Native QNX simulator"] --> E["JSONL events"]
    E --> F["Runtime evidence parser"]

    C --> G["Readiness analysis"]
    F --> G
    G --> H["Observed timing analysis"]
    H --> I["What-if model"]
    H --> J["Report model"]
    I --> J
    J --> K["CLI / JSON / HTML"]
```

## QNX integration

SLMScope was developed and tested using:

\- QNX Software Development Platform 8.0.
\- QNX OS 8.0.0, x86_64.
\- QNX qcc cross-compiler, GCC 12.2.0.
\- Oracle VirtualBox 7.2.22.
\- Four virtual CPUs and 2 GB RAM.

Native C instrumentation was compiled for QNX and executed
inside the QNX virtual machine.

Two experiments were launched using separate SLM instances
without modifying the original system SLM configuration.

The recorded experiments are included in this repository.

See [QNX evidence and reproduction guide](EVIDENCE.md).

## Experimental results

The baseline experiment used three dependent application simulators:

```mermaid
flowchart LR
    A["Database"] --> B["Backend"]
    B --> C["Frontend"]
```

A prediction was recorded before a second experiment in which
the database simulator's initialization delay was changed from
1500 ms to 1000 ms.

| Metric | Result |
|---|---:|
| Baseline observed makespan | 2670.241 ms |
| Predicted makespan | 2168.833 ms |
| Validation observed makespan | 2084.430 ms |
| Absolute prediction error | 84.404 ms |
| Absolute percentage error | 4.05% |

The prediction error applies to this particular experiment pair.
It does not establish general model accuracy.

See [Experimental validation](docs/EXPERIMENTAL_VALIDATION.md)
for methodology, results, and limitations.

## CLI reference

```text
slmscope analyze <config>
    [--events <jsonl>]
    [--what-if <component=duration-ms>]
    [--json <output>]
    [--html <output>]
```

The examples in this repository use `dotnet run` to invoke the CLI.

### Exit codes

| Code | Meaning |
|---:|---|
| 0 | Analysis completed successfully |
| 1 | Invalid input or execution error |
| 2 | Invalid dependency graph |
| 3 | Application readiness constraint violation |
| 4 | Incomplete evidence or unavailable prediction |

A successful static analysis validates the supported dependency
graph, not every possible QNX SLM configuration rule.

## Evidence integrity

On Windows:

```shell
powershell -NoProfile -File scripts/verify-evidence.ps1
```

On systems with PowerShell 7:

```shell
pwsh -NoProfile -File scripts/verify-evidence.ps1
```

The recorded SHA-256 checksums detect changes to the
archived evidence files.

Checksums and source metadata do not constitute cryptographic
attestation of the measurement environment.

## Repository structure

```text
src/           .NET analysis engine and CLI
tests/         Automated xUnit tests
native/        QNX C instrumentation
dashboard/     Interactive HTML report template
samples/       Example configuration for offline analysis
experiments/   Experiment configuration and recorded prediction
evidence/      Recorded QNX experiments and checksums
scripts/       Evidence verification utilities
docs/          Experimental validation documentation
.github/       Continuous integration workflow
```

## Scope and limitations

SLMScope is a diagnostic and exploratory developer tool.

\- The parser supports component-level dependency configurations.
\- SLM modules, wildcard membership, and external XML entities
  are not supported.
\- Known auxiliary configuration fields may be parsed over
  without modeling their runtime behavior.
\- The original value of an unrecognized wait mode is preserved
  and reported in diagnostics.
\- Application readiness is not equivalent to SLM activation.
\- Runtime readiness comparisons require consistent run metadata.
\- Metadata consistency does not establish a shared boot session,
  measurement authenticity, or configuration identity.
\- The weighted dependency path is not a measured kernel
  scheduling critical path.
\- Observed gaps cannot be attributed exclusively to SLM.
\- What-if outputs are hypothetical model results.
\- The recorded experiments use native application simulators,
  not production databases or backend applications.
\- Only one baseline and one validation run were compared.
\- Virtual machine measurements do not establish hard real-time
  performance guarantees.

SLMScope does not change production SLM configurations,
replace the QNX scheduler, or certify system safety.

## License

Distributed under the MIT License.

See [LICENSE](LICENSE).

QNX software, SDKs, and virtual machine images are not included.

## References

\- [QNX SDP 8.0 documentation](https://www.qnx.com/developers/docs/8.0/)
\- [QNX SLM utility reference](https://www.qnx.com/developers/docs/8.0/com.qnx.doc.neutrino.utilities/topic/s/slm.html)
\- [QNX slmctl utility reference](https://www.qnx.com/developers/docs/8.0/com.qnx.doc.neutrino.utilities/topic/s/slmctl.html)
\- [QNX Global Hackathon](https://qnx.devpost.com/)

\---

Developed by Deniz.

## Dashboard gallery

### What-if timing comparison

![Observed and hypothetical startup timing comparison](docs/screenshots/what-if-analysis.png)

### Synthetic readiness diagnostic example

![Clearly labeled synthetic readiness mismatch example](docs/screenshots/synthetic-diagnostics.png)

The diagnostic example above uses artificial timestamps, not recorded QNX measurements.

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
