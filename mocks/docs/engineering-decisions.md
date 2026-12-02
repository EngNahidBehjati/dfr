# DataFlowRunner — Engineering decision record

**Scope:** Tasks 1 and 2, with handoff to Tasks 3 and 4.  
**Status:** implementation review complete for the known interfaces; final build, real Kafka execution and security verification pending.  
**Source baseline:** DFR `main` at `667316752f85ed1c3aaf97e14d6f7b326062754d`; Wolverine `V5.9.1` at `8c7302d99cd733ab1bf8b60142f2a41f1cfd0d6e`. Local uncommitted changes and real external-service source are not available to the reviewer.

## Objectives and acceptance boundary

The interview specification asks for a successful build, replacement services for Builder (REST) and Executor (Kafka/Wolverine), a complex graph E2E through the Run API, and migration to gRPC with the same E2E test passing. It emphasizes readable, maintainable code. We model the external interfaces Runner actually uses; we do not rebuild ETL, SQL execution, a real identity provider, or a complete production messaging system. User-requested error and security scenarios extend the baseline requirement. No finite mock can establish every possible implementation behavior of an unseen service.

## Decision log

| ID | Decision | Reason and trade-off |
|---|---|---|
| D01 | Keep C# / .NET 8 and existing Runner architecture. | Minimize unrelated migration risk; reuse the actual runtime contracts. |
| D02 | Restore proprietary NuGet packages locally; use public feeds for public packages. | Reproducible build without publishing proprietary artifacts. Local packages remain outside source control. |
| D03 | Build the original solution before running tests with `--no-build --no-restore`. | Existing output-path conventions depend on the solution; project-only builds can target a different directory. |
| D04 | Supply missing AM configuration and substitute the authenticated-user provider in test setup, not production code. | Restore baseline tests without introducing a production authentication bypass. This does not test real AM authentication. |
| D05 | Separate mocks into `mocks/Mocks.sln` and a local build-properties file. | Avoid production project references, output settings and proprietary dependencies in standalone test services. Two solutions cost a small amount of build coordination. |
| D06 | Use ASP.NET Core Minimal APIs for Builder and a .NET Worker for Executor. | Real HTTP and Kafka boundaries with little infrastructure code. In-process NSubstitute cannot exercise the wire path. |
| D07 | Keep the three REST routes and DTO property names aligned with actual Runner clients; check via real Refit clients. | Prevent serialization or route drift. Local DTOs avoid coupling mock compilation to production internals; copied contracts require maintenance if the protocol changes. |
| D08 | Keep plugin configuration as opaque JSON. | Runner transports it rather than interpreting plugin semantics; a simulated ETL parser would add false assumptions. |
| D09 | Catalog immutable-by-convention fixture data by pipeline ID. | Deterministic shared data; no DB, repository layer or admin framework. Never mutate collections during requests. |
| D10 | Keep topology versions, configuration histories and dynamic parameter definitions independent. | Their API lookup keys differ. Explicit fixture ordering selects latest config; numeric maximum selects latest topology. These are simulator policies, not verified real Builder rules. |
| D11 | Validate ordinary fixture references and configuration consistency. | Fail fast on accidentally broken graph data; avoid hiding a fixture defect as a Runner defect. Invalid graphs are deliberate negative inputs, not ordinary fixtures. |
| D12 | Preserve SamplePipeline and existing IDs; add Complex, Parameters, Single Node and Change fixtures. | Regression safety and compact, reusable coverage of forks, joins, multiple roots, disconnected components, and version changes. |
| D13 | Reuse the five-node, six-edge complex graph from Runner test structure; add a six-node v2. | A real dependency graph rather than a trivial chain exercises scheduling; v1 is the stable E2E input. |
| D14 | Cover eight Runner parameter types, scalar/list, required/optional, shared IDs and default values. | Exercise definitions without reimplementing Runner validation. Live changes to parameter definitions are deferred. |
| D15 | Make Builder faults independent of fixtures with an endpoint filter and stable alias IDs. | Normal and fault cases coexist without restart or mutable global test state. Aliases reuse graph IDs inside the fixture; externally requested execution IDs must still be preserved. |
| D16 | Preserve optional startup fault overrides; use typed operation/fault enums. | Support targeted variations while catching operation-name mistakes at compile time. Unversioned topology is a request selector, not proof of authorization intent. |
| D17 | Avoid a runtime admin API or per-request changes to Runner solely for testing. | KISS, isolation, lower time cost. A static scenario cannot model every transient per-request sequence. |
| D18 | Use local single-broker KRaft Kafka and Wolverine 5.9.1, matching Runner. | Exercise actual serialization/envelope/transport behavior before gRPC. Docker availability and consumer readiness are prerequisites. |
| D19 | Preserve message identities, payload fields, topic directions and partition keys. | Cross-service correlation and graph ordering are protocol requirements. Do not substitute raw JSON for a Wolverine envelope. |
| D20 | Treat table-query and retry messages as request/reply and use matching cascading replies. | Wolverine 5.9.1 marks requested reply types as responses; ordinary report publishing is not equivalent. Verify with the real broker. |
| D21 | Separate transport adapters from ExecutorSimulator and scenario resolution. | Reuse execution behavior during gRPC migration. Avoid defining a future gRPC protocol before Task 3. |
| D22 | Store per-graph/node attempts in memory, protect transitions with a short lock, never await I/O under it. | Allow concurrent graphs and cancellation without unnecessary persistence. Restart clears state and scheduled work. |
| D23 | Use internal attempt IDs and report claims to suppress obsolete normal completions. | Prevent common cancellation/disposal races; allow deliberate stale reports. No wire attempt ID or transactional broker acknowledgement exists, so exactly-once is not guaranteed. |
| D24 | Distinguish operation outcome from report delivery. | Success, failure, access denial, missing/duplicate/delayed/incorrect reports can be composed without a class per combination. Invalid combinations fail fast. |
| D25 | Use deterministic built-in alias scenarios and startup-configured rules. | Reproducible execution with no test-only fields added to production messages. The completion review extends 40 aliases to 52 and rejects duplicate configured rule keys. |
| D26 | Return only documented report types; do not invent reports for Dispose or ChangeProcessor. | Runner has no matching report handler for these commands. Simulate their side effects and observable consequences instead. |
| D27 | Treat management Cancel/Retry handlers as optional stand-ins. | Their true consumer ownership is not established. Retry produces a scripted result/new ID, not a real scheduled job. Disable if another real consumer exists. |
| D28 | Supply fixed typed table rows and row counts; optional schema and failure/empty cases. | Contract coverage without implementing OData or a query engine. Results are not actual plugin outputs or stateful table storage. |
| D29 | Model application authorization using scripted outcomes and optional expected UserId. | Test identity propagation and failure handling, not token validity or actual permission rules. |
| D30 | Separate real transport faults from application reports. | Broker loss, DNS, TLS, SASL and ACL rejection can prevent delivery entirely. A domain failure report would misrepresent those conditions. |
| D31 | Provide an optional disposable secured Kafka lab with separate ports and generated certificates. | Reproduce password, trust and ACL failures without changing the original plaintext development broker or production Runner. The lab requires Docker and OpenSSL and is not production security. |
| D32 | Preserve existing tests; defer new independent mock tests at the user's request. | Limited interview time; focus on actual Runner compatibility and the required E2E. Risk: new simulator logic lacks independent automated regression coverage. |
| D33 | Use unique shared topic prefixes and consumer groups in isolated runs; check assignment, not only process startup. | Runner report consumer starts at Latest; a report can otherwise be missed before subscription assignment. A restarted mock using Earliest may replay retained messages. |
| D34 | Preserve production Runner behavior until failure scenarios expose a concrete issue. | Separate simulator work from bug fixes. Initialization failure and unsuccessful cancellation handling are review findings, not silently corrected behavior. |
| D35 | Use small commits and keep mock source, scenario docs and run instructions together. | Reviewable and reversible work. Build/verify locally before committing. |
| D36 | Stop expanding mocks after the required contracts and meaningful fault dimensions are implemented. | Avoid an unbounded Cartesian product of faults. Task 3 E2E supplies the next substantive integration evidence; Task 4 must preserve it. |

## Evidence and open verification

- Earlier baseline: user reported all 658 tests passing after the initial Builder compatibility work. Later mock additions have not been independently built here; that earlier result does not verify them.
- Current package: 52 built-in Executor aliases, 15 Builder fault aliases from the preceding implementation, five normal Builder fixtures and seven topology snapshots. These are implementation inventories, not counts of verified behavior. The three Builder REST endpoints and the nine outgoing/eight incoming known Executor/management message types define the current interface scope.
- The source audit identified Runner's initialization report handler tracking only success, and its cancellation handler recording cancellation even when `IsSucceeded=false`. Test and document the observed result before changing Runner.
- New security lab: syntax/config structure checked locally; no actual broker probe, Runner run, .NET compilation or end-to-end execution was performed by the reviewer.
- Deferred: true external-service contract verification, real AM token/permission scenarios, raw malformed Kafka envelope injection, broker redelivery and network partition verification, all combinations of runtime faults, live parameter changes, invalid topology fixtures and publication of Builder change events. These are not claimed complete. The original Runner remains plaintext for the broker lab; secure Runner authentication would require additional client configuration.

## External Service Simulation Boundary

Simulate observable behavior, not undocumented internal
implementation.

The mock services reproduce the known Runner-facing contracts
and provide controlled responses for testing.

Unknown business rules, internal execution algorithms,
deduplication policies and recovery mechanisms must not be
implemented unless supported by evidence or explicitly needed
for a documented test scenario.

Simulator-specific policies must not be presented as verified
behavior of the real external services.

## Simulator lifecycle

The executor simulator is an ephemeral, single-instance test service.

Independent test runs use fresh Runner and Executor processes,
isolated Kafka topic prefixes and consumer groups, and a new journal.

Graph state is removed when a simulated Dispose operation succeeds.
No automatic expiration or production-grade state recovery is implemented.

Process cleanup is the responsibility of the test environment.

## Task 2 release gate and Task 3 handoff

1. Apply the reviewed files without overwriting local fixes (`SamplePipeline.NodeVariables` maps `pair.Value.VariablesList`). Build both solutions and run the existing regression suites.
2. Start the healthy local broker and both mocks; confirm normal and failure Builder requests, topic agreement, and actual consumer assignment. Obtain a real Runner-to-Executor initialize/execute/report exchange. The first Task 3 E2E can serve as that proof instead of duplicating the same test.
3. If requested security verification is feasible, run the disposable lab's `verify` command, then exercise Runner with a valid and invalid secure Executor connection; document results separately. The raw network/auth fault matrix is not a substitute for execution evidence.
4. Task 3: use complex pipeline `a1000000-0000-4000-8000-000000000001`, version 1. Verify the Run API and eventual successful node states; observe actual command order and ensure Join is never dispatched before all prerequisites succeed. Use bounded waits and isolate each run. A failed-branch test should verify the Join is not dispatched. No assertions should require Kafka-specific details if they are meant to survive the gRPC migration.
5. Task 4: change the Runner/Executor transport only after the E2E baseline passes. Reuse the simulator outcomes and business expectations, preserve regression evidence, and document any intentional protocol changes.

**Acceptance status:** pending local compile and runtime evidence; not signed off as a completed Task 2. This document is a decision record, not a claim of successful execution.

