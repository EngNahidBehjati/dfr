# DFR Mock Executor update — apply as one change

Source baseline reviewed: EngNahidBehjati/dfr main at 667316752f85ed1c3aaf97e14d6f7b326062754d; Wolverine tag V5.9.1 at 8c7302d99cd733ab1bf8b60142f2a41f1cfd0d6e. These are source files for the mock projects developed in the conversation, not an independently built repository. .NET SDK, local branch, proprietary packages and running broker were unavailable in the authoring environment. Compile and runtime verification remain required. No new automated tests are added, per current project decision.

## 1. Copy the files

From the DFR repository root, copy/merge the `mocks/` directory from this archive into the existing `mocks/` directory. Only two existing files are replaced: `NodeExecutorEngine.Mock/Handlers/InitializeDataFlowExecutionHandler.cs` and `NodeExecutorEngine.Mock/Messaging/KafkaMessaging.cs`. Review `git diff` before replacing locally modified files. Other files are new. Do not remove the four existing initialization contract files (`InitializeDataFlowExecutionCommand`, `DataFlowExecutionInitializedReport`, `ProcessorInfo`, `GraphExecutionError`), existing `KafkaSettings`, project references, appsettings, or tests. Do not change the production Runner project. The unchanged `InitializeDataFlowExecutionHandler.Handle(command)` still serves the earlier tests, and its success factory is reused by the new adapter; the original handler is not registered for message discovery.

## 2. Modify existing Executor Program.cs

Add the following using directives if absent:

```csharp
using Microsoft.Extensions.DependencyInjection;
using NodeExecutorEngine.Mock.Simulation;
```

Immediately after `var kafkaSettings = KafkaSettings.FromConfiguration(builder.Configuration);`, register the singleton:

```csharp
builder.Services.AddSingleton<ExecutorSimulator>();
```

In the existing `AddWolverine` callback replace only the old call with:

```csharp
KafkaMessaging.Configure(options, kafkaSettings, builder.Configuration);
```

Keep the original `Main`, host creation, content root, `ExtensionDiscovery.ManualOnly`, `AddWolverine`, and `builder.Build().Run()`. Do not add a second Wolverine setup. This change and the replacement messaging file must be applied together before building.

## 3. Modify existing Builder PipelineCatalog.cs

Keep your corrected `CreateSamplePipeline()` and all pipeline definitions unchanged. Keep `using DataFlowBuilder.Mock.Scenarios;` (add it only if absent). Replace only `Find` with:

```csharp
internal static PipelineFixture? Find(Guid pipelineId)
{
    if (Pipelines.TryGetValue(pipelineId, out var pipeline))
    {
        return pipeline;
    }

    var scenario = FaultScenarioCatalog.Find(pipelineId);
    var basePipelineId = scenario?.BasePipelineId
        ?? ExecutorScenarioAliases.BasePipelineId(pipelineId);

    return basePipelineId is Guid baseId
        ? Pipelines.GetValueOrDefault(baseId)
        : null;
}
```

This retains every previous builder fault scenario and maps 40 new Executor-specific IDs to the existing ComplexPipeline. Builder always returns normal data for these new IDs, unless its own explicit startup overrides are configured. All aliases share the original node/port IDs; the executor state is keyed by GraphExecutionId and node ID. For the interactive Runner path, the initialization command uses DataFlowExecutionId for GraphExecutionId and DataFlowId, and the Builder uses that ID to fetch the pipeline. If a scheduled/managed execution uses a distinct execution ID, configure rules for the actual GraphExecutionId instead. Do not rewrite the IDs in reports to the base pipeline ID.

## 4. Build and verify the previous tests

```bash
dotnet build mocks/Mocks.sln --no-restore
dotnet test mocks/Mocks.sln --no-build --no-restore
```

Run the existing Runner unit/integration suites after building the original solution using the project's established commands. Their passing does not prove that the new real Kafka path works. Do not change expectations just to make failures disappear. Check the git diff and apply the scenario documentation (`SCENARIOS.md`, `NETWORK.md`) to the mock READMEs or retain the files under a docs directory.

## 5. Start services (requires Docker/Kafka for this step)

```bash
docker compose up -d --wait --wait-timeout 180 kafka
dotnet run --project mocks/DataFlowBuilder.Mock/DataFlowBuilder.Mock.csproj --no-build --no-restore -- --urls http://127.0.0.1:5000
```

In a different terminal, run:

```bash
dotnet run --project mocks/NodeExecutorEngine.Mock/NodeExecutorEngine.Mock.csproj --no-build --no-restore -- --AppSettings:Kafka:BootstrapServer=127.0.0.1:9092 --AppSettings:Kafka:TopicPrefix=dfr-local- --AppSettings:Kafka:ConsumerGroupId=dfr-local-executor
```

Runner must use the same bootstrap address and prefix. Runner also gives precedence to `AppSettings:NodeExecutorEngine:DataFlowExecutionKafkaBootstrap` if configured. The Runner report consumer uses a random group and `AutoOffsetReset.Latest`; ensure it is subscribed/assigned before sending commands. A started process or a broker healthcheck alone does not establish consumer readiness. Use a fresh shared prefix/group for each isolated integration run, otherwise old commands can replay under Earliest. Do not use shared production topics. If another service consumes management commands in the same environment, disable our optional management handlers using `--MockExecutor:EnableManagementHandlers=false`.

Builder sanity check for executor-specific scenario 8 (normal Builder response expected):

```bash
curl -i 'http://127.0.0.1:5000/api/v2/pipelines/a6000000-0000-4000-8000-000000000008/topology?version=1'
```

Expected: HTTP 200; version 1 with 5 nodes and 6 edges. For the main E2E use the actual Runner Run API with the original complex pipeline ID `a1000000-0000-4000-8000-000000000001` and version 1. For the failure scenario, substitute the alias ending `000000000008`. The executor should report failure for Node B with the original node ID and alias execution ID; Runner should record the failure and not run a join that requires B. The Runner API request body, auth and readiness setup must be taken from the actual integration harness; this package does not invent an API payload.

Commit after successful build and regression checks:

```bash
git add mocks/NodeExecutorEngine.Mock mocks/DataFlowBuilder.Mock/Scenarios/ExecutorScenarioAliases.cs mocks/DataFlowBuilder.Mock/Fixtures/PipelineCatalog.cs
git diff --cached --check
git diff --cached --stat
git commit -m "feat(mock-executor): simulate execution lifecycle and failure scenarios"
```

## Boundaries

- This is a deterministic in-memory service simulator, not an ETL implementation, real identity provider, or durable transactional executor. Restart clears state and scheduled reports. No data is read from the real database or plugin configuration; outcomes are selected by rule. Normal graphs and parameters use existing Builder fixtures.
- Graph and node IDs are isolated by dictionary keys and state transitions are locked. No lock is held during delays or I/O. A pending attempt has an internal token; pending duplicate commands reuse its plan. Completion claims avoid duplicate normal local completion, and exceptions thrown by the publish call release the claim. Broker acknowledgement is not atomic with the in-memory state: exactly-once delivery is not guaranteed. A replay after completion cannot be distinguished from an intended rerun because the command carries no attempt ID. An actual race may send both completion and cancel reports when completion has already claimed the attempt. Deliberate `AllowLateCompletion` can also publish an obsolete report after cancel/dispose/re-execute.
- Initialization and cancellation delays delay the report, not the state transition. Initialization can succeed internally with a dropped/delayed report. Failure leaves an uninitialized graph uninitialized; Execute against missing state sends the real graph-not-initialized report. Normal cancel is idempotent and removes pending work even when no node was running. Dispose removes the graph, and ChangeProcessor changes stored metadata; neither has a corresponding response contract in Runner. ProcessorUnavailable on ChangeProcessor marks subsequent executions failed. These state policies are simulator choices, not verified real-executor internals.
- Query responses are deterministic rows with all nine known column type enum values, optional schema, or empty/failure data. OData is accepted but not evaluated. Query rows are not actual computed plugin outputs and are intentionally independent of graph state. The retry reply generates a new ID, but does not execute a new real job or add new Builder fixtures. Management topics are optional stand-ins; their true consumer ownership is not established.
- For query/retry, Wolverine 5.9.1 cascading responses match ReplyRequested and set IsResponse. Returning no response can send a negative acknowledgement. Built-in timeout cases hold beyond the baseline client timeout before returning an empty list; delayed RPC-style handlers occupy their inline consumer, so run those cases on an isolated broker prefix. Real loss/timeouts must also be tested at the broker/network layer.
- Security rules emulate application access denial only. Kafka security is configured separately. The current Runner baseline does not configure SASL/TLS client settings, and the existing broker is plaintext. Real broker authentication/ACL/TLS verification requires a secured test broker and compatible client configuration. See NETWORK.md.
