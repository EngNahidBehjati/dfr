# DataFlowRunner

.NET 8 data-flow orchestration service with standalone external-service simulators for local development and integration testing.

DataFlowRunner retrieves versioned pipeline topologies, node configurations and dynamic parameter definitions from DataFlowBuilder. It builds an execution graph, dispatches eligible nodes to NodeExecutorEngine, processes execution reports and updates node states. The mock services in this repository make the known Builder and Executor interfaces available without requiring access to their original implementations.

## Delivery status
| Interview task | Status |
| --- | --- |
| 1 — Restore and build the existing solution | Completed |
| 2 — Mock DataFlowBuilder and NodeExecutorEngine | Completed |
| 3 — End-to-end testing | Implemented; complex graph E2E passed locally |
| 4 — Migrate Kafka communication to gRPC | Out of scope for this delivery |

See [Verification](mocks/docs/VERIFICATION.md) for the recorded evidence, reproduction instructions and outstanding checks. Implementation of a scenario does not imply that it has been exercised end to end.


## Task 3 — End-to-end architecture decisions

| Decision | Rationale |
| --- | --- |
| Use standalone service processes | Verify actual service boundaries and runtime configuration. |
| Use a deterministic ten-node fixture | Exercise independent roots, fan-out, joins and dependent execution. |
| Use JsonElement for opaque JSON | Preserve payload structure without introducing unnecessary typed models and maintenance overhead. |
| Avoid a generic GraphBuilder | One explicit graph fixture satisfies the current requirement. Introduce an abstraction only when meaningful reuse is demonstrated. |
| Use controlled report completion | Verify intermediate execution states without relying on arbitrary timing. |
| Claim held reports atomically | Prevent competing completion requests from claiming the same pending attempt. |
| Reuse the execution journal | Observe real interactions without adding another storage mechanism. |
| Preserve duplicate observed commands | Avoid hiding delivery or scheduling defects. |
| Use independent test expectations | Prevent the test oracle from inheriting fixture implementation errors. |
| Use bounded polling | Avoid arbitrary sleeps and indefinite waits. |
| Verify Kafka consumer assignments | Reduce startup-related message loss. |
| Keep business scenarios transport-independent | Preserve the scenario during future gRPC migration. |
| Isolate each test environment | Prevent contamination by previous executions. |
| Clean up only owned resources | Avoid disrupting unrelated services or Kafka resources. |
| Preserve diagnostic artifacts | Support reproducibility and failure investigation. |
| Avoid an unnecessary AM mock | The current Runner uses a hardcoded identity and does not invoke AM in this execution path. |
| Keep E2E separate from normal regression suites | Avoid making routine unit testing dependent on external infrastructure. |
| Defer additional negative scenarios | The current delivery requires a complex graph E2E, not exhaustive system verification. |
| Defer gRPC migration | Task 4 belongs to a subsequent delivery. |


## Task 3 — End-to-end verification

Run the complete delivery verification from the repository root:

    bash scripts/verify-task3.sh

The verification script builds the services, runs the existing
regression suites, starts Kafka and executes the E2E tests.

The primary E2E test is:

    RunComplexGraphTests
        .Run_ShouldExecuteComplexGraph_InDependencyOrder

The test uses standalone service processes, real HTTP requests
and real Kafka communication through Wolverine.

### Complex graph

```mermaid
flowchart LR
    A --> C
    B --> D
    C --> E
    C --> F
    E --> G
    F --> G
    G --> H
    D --> H
    H --> I
    H --> J


## Architecture

```mermaid
flowchart LR
    T[API client / integration test] -->|Run API and node states| R[DataFlowRunner]
    R -->|HTTP / Refit| B[DataFlowBuilder Mock]
    B --- F[In-memory pipeline fixtures]
    R -->|Commands| K[(Kafka broker)]
    K -->|Commands| E[NodeExecutorEngine Mock]
    E -->|Reports and replies| K
    K -->|Reports and replies| R
    E --- S[Scenario simulation]
    E -.-> J[Optional execution journal]
```

| Component | Responsibility |
| --- | --- |
| DataFlowRunner | Graph construction, execution orchestration, state transitions and report processing. |
| DataFlowBuilder Mock | Deterministic REST responses for topology, configuration and dynamic parameters. |
| NodeExecutorEngine Mock | Kafka command handling and controlled execution reports, query replies and management outcomes. |
| Kafka | Actual message transport; Wolverine 5.9.1 handles message routing and envelopes. |
| Execution journal | Optional JSON Lines record of received commands and prepared/requested reports for test assertions. |

The mocks are independent .NET applications in a separate solution. They reproduce the Runner-facing contracts, not the undocumented internals of the external services. Kafka remains the transport for this delivery; gRPC migration is a later task.

## Repository layout

```text
.
├── DataFlowRunner/
│   ├── DataFlowRunner.sln
│   ├── DataFlowRunner/
│   ├── DataFlowRunner.Tests/
│   ├── DataFlowRunner.Integration.Tests/
|   └── DataFlowRunner.EndToEnd.Tests/
├── mocks/
│   ├── Mocks.sln
│   ├── DataFlowBuilder.Mock/
│   ├── DataFlowBuilder.Mock.Tests/
│   ├── NodeExecutorEngine.Mock/
│   ├── NodeExecutorEngine.Mock.Tests/
│   ├── SharedTestData/
│   └── docs/
├── scripts/
├── compose.yaml
├── NuGet.Config
└── README.md
```

## Prerequisites

- .NET 8 SDK.
- Docker Engine with Docker Compose v2 and permission to access the Docker daemon.
- Bash, GNU `timeout` and `curl` for the local setup and broker smoke test. Python 3 is optional for JSON inspection.
- Network access to the configured public NuGet source and the Kafka container image.
- Authorized copies of the proprietary `Mohaymen.Localization.Asp` and `Mohaymen.LanguageDictionaryGenerator` NuGet packages for the Runner solution. Place the required packages in the repository's `nugets/` directory, or configure the authorized company package feed. The local packages and feed credentials must not be committed.

The mock solution does not depend on the proprietary Runner packages. Create the local source directory if necessary (`mkdir -p nugets`) before restoring with the repository's NuGet configuration.

All shell commands below assume Linux/Bash and the repository root, unless stated otherwise. Use a disposable local environment, not a shared or production Kafka broker.

## 1. Build and run the regression suites

```bash
mkdir -p nugets

dotnet restore mocks/Mocks.sln --configfile NuGet.Config
dotnet build mocks/Mocks.sln --no-restore
dotnet test mocks/Mocks.sln --no-build --no-restore

dotnet restore DataFlowRunner/DataFlowRunner.sln --configfile NuGet.Config
(
    cd DataFlowRunner
    dotnet build DataFlowRunner.sln --no-restore
    dotnet test DataFlowRunner.Tests/DataFlowRunner.Tests.csproj --no-build --no-restore
    dotnet test DataFlowRunner.Integration.Tests/DataFlowRunner.Integration.Tests.csproj \
        --no-build --no-restore
)
```

Build the Runner **solution**, rather than building its individual project before using `--no-build`. The existing MSBuild output paths depend on the solution context. Stop and investigate any restore, build or test failure before continuing. The normal regression suites do not require the external mock processes; the real-Kafka smoke test is explicitly opt-in.

## 2. Start the local Kafka broker

```bash
docker info
docker compose config --quiet
docker compose up -d --wait --wait-timeout 180 kafka
docker compose ps
bash scripts/kafka-smoke-test.sh
```

The Compose configuration runs Apache Kafka 4.1.2 in single-broker KRaft mode. The host listener is `127.0.0.1:9092`; commands executed inside the Kafka container use `kafka:19092`. The local broker uses plaintext communication and is intended only for testing.

Expected broker probe result: `Kafka smoke test PASSED.` This probe verifies broker-level produce/consume functionality, not Wolverine contract compatibility or graph execution.

## 3. Start DataFlowBuilder Mock (terminal A)

```bash
dotnet run --project mocks/DataFlowBuilder.Mock/DataFlowBuilder.Mock.csproj \
    --no-build --no-restore -- --urls http://127.0.0.1:5000
```

Keep this terminal open. From a separate terminal, check the version-1 complex topology:

```bash
curl --fail-with-body -sS \
    'http://127.0.0.1:5000/api/v2/pipelines/a1000000-0000-4000-8000-000000000001/topology?version=1'
```

Expected: HTTP 200 and a topology with five plugins and six links.

## 4. Start NodeExecutorEngine Mock (terminal B)

Choose a new run ID for each independent execution and use exactly the same ID in terminal C. `review-002` is an example; use an unused value if it already exists. Start with a clean shell without security or fault overrides from previous experiments.

```bash
export RUN_ID=review-002
source scripts/local-kafka-env.sh "$RUN_ID"

mkdir -p "$PWD/artifacts/kafka-smoke/$RUN_ID"
export MockExecutor__JournalPath="$PWD/artifacts/kafka-smoke/$RUN_ID/execution.jsonl"

dotnet run --project mocks/NodeExecutorEngine.Mock/NodeExecutorEngine.Mock.csproj \
    --no-build --no-restore
```

Keep the worker running. It listens to Kafka rather than exposing an HTTP port. The journal must be a new file; it deliberately refuses to overwrite an existing one. Use synthetic fixture data only and keep journals outside version control.

The environment helper sets matching bootstrap addresses and a run-specific topic prefix for both services. The effective topic names are `<prefix>dataflow-command`, `<prefix>dataflow-report`, `<prefix>dataflow-management-command`, `<prefix>retry-execution` and `<prefix>pipeline-changes`. Runner also supports the higher-priority `AppSettings:NodeExecutorEngine:DataFlowExecutionKafkaBootstrap` configuration key; the helper sets both bootstrap keys consistently.

## 5. Run the real-transport execution smoke test (terminal C)

The smoke-test delivery includes `DataFlowRunner.Integration.Tests/MockServices/KafkaExecutionSmokeTests.cs` and a `useRealKafka` option on `WebApplicationFactoryCreator.Create`. These local changes are required for the command below and must be included in the submitted revision. If the file or option is absent, update the checkout before running this step.

```bash
export RUN_ID=review-002
source scripts/local-kafka-env.sh "$RUN_ID"
export DFR_KAFKA_SMOKE=1

cd DataFlowRunner
dotnet build DataFlowRunner.sln --no-restore
dotnet test DataFlowRunner.Integration.Tests/DataFlowRunner.Integration.Tests.csproj \
    --no-build --no-restore \
    --filter 'FullyQualifiedName~KafkaExecutionSmokeTests' \
    --logger 'console;verbosity=detailed'
unset DFR_KAFKA_SMOKE
```

The test starts the actual Runner application using `WebApplicationFactory`/ASP.NET Core TestServer. Only external authentication and authorization dependencies are substituted in the test host; the original Kafka extension is retained. Runner communicates with the standalone Builder via real HTTP and with the Executor via real Kafka. This does not start a publicly accessible Runner HTTP listener or verify real Access Management authentication.

Before issuing the Run request, the test queries Kafka using `Confluent.Kafka`'s Admin Client and waits for stable groups with the expected command and report partition assignments. It then invokes the Run API and polls the node-states API until all five expected nodes are `Succeeded` or the bounded wait expires. A successful HTTP Run response alone is not sufficient.

Expected result: one test passed, zero failed, and all five nodes in the successful state. The earlier broker-level probe and ordinary local-queue integration tests are not substitutes for this test.

## Execution example: complex pipeline

Pipeline ID: `a1000000-0000-4000-8000-000000000001`, version `1`.

```mermaid
flowchart TD
    Root[Root · 11] --> A[Node A · 12]
    Root --> B[Node B · 14]
    A --> Child[Child · 13]
    A --> Join[Join · 15]
    Child --> Join
    B --> Join
```

The suffixes above correspond to the final digits of the fixture node GUIDs. A and B have no dependency on each other. Join depends on A, Child and B; a correct execution must not dispatch Join before all three prerequisites succeed.

The following sequence illustrates the successful flow observed in the smoke run. It is not a requirement that independent branches finish in this exact order.




| Verification | Description |
|---|---|
| Graph execution | Ten nodes and ten dependency edges |
| Root scheduling | Independent execution of A and B |
| Fan-out | C schedules E and F; H schedules I and J |
| Join | G and H wait for all required predecessors |
| Message contracts | Validate identifiers, configurations and parameters |
| Execution states | Verify eleven controlled checkpoints |
| Final result | All ten nodes must succeed |
| Isolation | Fresh processes, topic prefixes and journals |
| Cleanup | Stop owned processes and remove owned Kafka resources |

---

## ۳. تکمیل Engineering Decisions

فایل:

```text
mocks/docs/engineering-decisions.md


```mermaid
sequenceDiagram
    participant T as API test
    participant R as Runner
    participant B as Builder Mock
    participant K as Kafka
    participant E as Executor Mock
    T->>R: POST run (version 1)
    R->>B: GET topology
    B-->>R: Graph definition
    R->>B: POST simple-variables
    B-->>R: Parameter definitions
    R->>K: Initialize command
    R->>B: POST config
    B-->>R: Node configurations
    R->>K: Execute Root
    R-->>T: HTTP 200
    K->>E: Initialize and Execute Root
    E->>K: Initialized and Root succeeded
    K->>R: Execution reports
    R->>K: Execute A and B
    K->>E: Execute A and B
    E->>K: A succeeded
    K->>R: A succeeded
    R->>K: Execute Child
    K->>E: Execute Child
    E->>K: B and Child succeeded (independent completion order)
    K->>R: Success reports
    R->>K: Execute Join
    K->>E: Execute Join
    E->>K: Join succeeded
    K->>R: Join succeeded
    T->>R: GET node-states (poll)
    R-->>T: All five nodes Succeeded
```

### Runner API used by the smoke test

| Method | Route |
| --- | --- |
| POST | `/api/data-flow-executions/{executionId}/run?dataFlowVersion=1` |
| GET | `/api/data-flow-executions/{executionId}/node-states` |

Run body for the complex fixture: `{"dynamicParameters": []}`. The smoke-test client sends these requests through TestServer, not through a localhost TCP port. For standalone Runner hosting outside this test, provide its actual Access Management configuration and external-service access as required by the original application; that setup is not part of the recorded verification.

## Mock contracts and scenarios

### DataFlowBuilder

| Method | Route |
| --- | --- |
| GET | `/api/v2/pipelines/{pipelineId}/topology` (optional `version`) |
| POST | `/api/v1/state/{pipelineId}/config` |
| POST | `/api/v1/pipelines/{pipelineId}/simple-variables` |

The fixture catalog includes simple, complex, dynamic-parameter, single-node and topology-change pipelines, with historical versions where applicable. Configuration payloads remain opaque JSON. Builder-specific fault aliases and optional configuration overrides support HTTP errors, delays and malformed responses. See the [Builder mock documentation](mocks/DataFlowBuilder.Mock/README.md).

### NodeExecutorEngine

The Executor supports initialization, node execution, cancellation, disposal, processor change, table query, row count and optional management cancel/retry simulation. It includes 52 built-in fault aliases and configurable rules for outcomes, delayed/missing/duplicate reports and incorrect correlation data. The aliases and fixture IDs are test data, not a production protocol extension. For example, alias `a6000000-0000-4000-8000-000000000008` scripts a failure on Node B in the complex pipeline.

See [Scenario reference](mocks/docs/SCENARIOS.md) for exact IDs, rule configuration and timeout requirements. The [network and security lab](mocks/docs/NETWORK.md) is optional and separate from the verified plaintext smoke path.

## Troubleshooting and shutdown

| Symptom | First check |
| --- | --- |
| Restore fails | Authorized proprietary packages and NuGet source configuration. |
| Broker fails to start | `docker compose logs --tail=150 kafka` and host port 9092. |
| Builder is unreachable | Terminal A, port 5000 and the configured BaseUrl. |
| Executor fails to start | Terminal B, bootstrap settings, scenario validation and whether the journal file already exists. |
| Readiness fails | Matching run IDs, topic prefix, active consumer groups and expected assignments. |
| Run request fails | Runner exception and Builder responses. |
| Execution stalls | Journal commands/reports, message routing, report-handler logs and the last observed node states. |

Inspect consumer assignments while the Runner test host is still running:

```bash
docker compose exec -T kafka /opt/kafka/bin/kafka-consumer-groups.sh \
    --bootstrap-server kafka:19092 --describe --all-groups --members --verbose
```

This CLI is a manual diagnostic; the smoke test uses the Admin Client rather than spawning a shell. A successful application startup log alone is not evidence of partition assignment.

After the test completes, stop Executor and Builder with `Ctrl+C` in their respective terminals. The test disposes its Runner host. From the repository root, run `docker compose stop kafka` if the broker is no longer needed. Use a new run ID, fresh Runner/Executor state and a fresh journal for each independent test. Do not remove unrelated topics or containers.

## Engineering decisions and limitations

**Simulate observable behavior, not undocumented internal implementation.**

- Preserve the existing Runner execution logic and use the actual wire contracts for its dependencies.
- Keep fixture data deterministic, share only the required test identities, and separate response simulation from transport handlers.
- Use ephemeral in-memory state and explicit test-environment isolation instead of a database, production recovery system or speculative deduplication policy.
- Keep real Kafka transport faults distinct from scripted application-level error reports. No real plugin execution, SQL/OData engine or production authentication is implemented by the mocks.
- A journal entry records an observation inside the mock; a publication request or return is not a broker delivery receipt. Neither the mock nor the smoke test establishes exactly-once delivery.
- The current successful run covers the main execution path only. Comprehensive fault-path, ordering and repeatability verification remains open; Kafka-to-gRPC migration is not yet implemented.

For rationale and trade-offs, see [Engineering decisions](mocks/docs/engineering-decisions.md). For the latest recorded verification status, see [Verification](mocks/docs/VERIFICATION.md), which supersedes older pending-status statements in the decision record for the happy-path run.
