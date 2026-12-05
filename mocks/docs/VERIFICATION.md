# Verification report — External service mocks

**Scope:** Tasks 1–2 and the initial execution smoke test for Task 3  
**Branch:** `02-mock-external-services`  
**Recorded run:** 2 December 2026, local log timestamps 22:39:12–22:39:24  
**Disposition:** Primary execution path passed; broader regression and failure-path sign-off remains open.

## 1. Revision and evidence provenance

The last remotely inspected implementation revision is `89c90a498fc1d0759a790d4732db19eb154cd8c8` (`fix(IntegrationTest): fix build problem`). The successful run was performed locally after adding the real-Kafka smoke test, the `useRealKafka` test-factory option and the Admin Client readiness check. Those additions were not present at the inspected remote revision. The exact commit corresponding to the local successful run has not been supplied; it must not be represented as a verified run of the remote commit alone.

The results below are transcribed from the developer's supplied local build, consumer-group and xUnit console output. They are not an independently repeated build, CI result or complete test-results archive. No unexecuted check is marked as passed.

## 2. Environment

| Item | Recorded configuration |
| --- | --- |
| Host | Linux, local development environment |
| MSBuild | 17.8.64+8859a167a |
| Test runtime | .NET 8.0.34, x64 |
| VSTest | 17.8.1 |
| xUnit VSTest adapter | 2.8.2 |
| Wolverine | 5.9.1 (runtime log: 5.9.1.0) |
| Kafka client | Confluent.Kafka 2.12.0, dependency of Wolverine Kafka 5.9.1 |
| Kafka | Apache Kafka 4.1.2, as specified by repository Compose configuration |
| Host Kafka address | `127.0.0.1:9092` |
| Builder endpoint | `http://127.0.0.1:5000` |
| Run ID | `review-001` |
| Topic prefix | `dfr-review-001-` |
| Executor consumer group | `dfr-review-001-executor` |
| Runner host | ASP.NET Core TestServer via WebApplicationFactory |
| Authentication | Test-only identity/authorization substitutions; real Access Management not exercised |

The broker image and Kafka client package versions are derived from the inspected configuration and dependency declarations, not from a separate runtime version probe.

## 3. Recorded results

| Check | Result | Evidence |
| --- | --- | --- |
| Runner solution build | PASS | `Build succeeded.`; 0 warnings, 0 errors; 5.31 s |
| Runner startup and Wolverine initialization | PASS | Application logs show started report and pipeline-change listeners |
| Consumer group stability and assignment | PASS | Manual group-state/member output showed expected topic partitions; subsequent Admin Client readiness gate passed |
| Real HTTP topology retrieval | PASS | GET returned HTTP 200 |
| Real HTTP dynamic-parameter retrieval | PASS | POST returned HTTP 200 |
| Real HTTP node configuration retrieval | PASS | POST returned HTTP 200 |
| Run API | PASS | Smoke-test HTTP 200 assertion passed |
| Kafka initialization report | PASS | Runner successfully processed `DataFlowExecutionInitializedReport` |
| Kafka node success reports | PASS | Runner successfully processed five node success reports |
| Final node states | PASS | Smoke-test assertion confirmed all five expected node IDs in `Succeeded` |
| Real-Kafka execution smoke test | PASS | xUnit: 1 passed, 0 failed; total elapsed 13.8651 s |
| Complete journal count and dependency assertions | NOT VERIFIED | Journal output and assertion results not supplied |
| Full final regression suite | NOT VERIFIED | Earlier results do not establish the final local revision's test status |
| Broker CLI smoke probe | NOT VERIFIED SEPARATELY | No successful `kafka-smoke-test.sh` output supplied for this report; real execution itself demonstrates transport functionality |

### Build evidence

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:05.31
```

### Test evidence

```text
Passed DataFlowRunner.Integration.Tests.MockServices.KafkaExecutionSmokeTests.Run_ShouldCompleteComplexPipeline_OverRealKafka [12 s]

Test Run Successful.
Total tests: 1
     Passed: 1
 Total time: 13.8651 Seconds
```

The reported time includes test host startup, consumer readiness and execution; it is not a production performance benchmark.

## 4. Successful execution trace

Pipeline: `a1000000-0000-4000-8000-000000000001`, version `1`. The fixture consists of five nodes and six directed edges. The following is an abbreviated reconstruction of the supplied Runner logs, using the original local timestamps.

| Time | Observed event |
| --- | --- |
| 22:39:14 | Wolverine report and pipeline-change listeners started. |
| 22:39:15 | Run API started; topology and dynamic parameters returned HTTP 200. |
| 22:39:15 | Initialization command publication returned successfully; configuration retrieval returned HTTP 200; initial execution command publication returned successfully. |
| 22:39:15 | Run API completed. |
| 22:39:22 | Initialization report processed; Root succeeded; two subsequent command publications recorded. |
| 22:39:23 | A succeeded; another command publication recorded. B and Child succeeded. |
| 22:39:23 | Subsequent command publication recorded after Child success. |
| 22:39:24 | Join succeeded; test host shut down and test passed. |

### Final node states

| Node | Node ID | Result |
| --- | --- | --- |
| Root | `a1000000-0000-4000-8000-000000000011` | Succeeded |
| A | `a1000000-0000-4000-8000-000000000012` | Succeeded |
| Child | `a1000000-0000-4000-8000-000000000013` | Succeeded |
| B | `a1000000-0000-4000-8000-000000000014` | Succeeded |
| Join | `a1000000-0000-4000-8000-000000000015` | Succeeded |

The logs are consistent with dependency-aware scheduling. They do not independently establish the precise count, identity and ordering of every received Execute command. Those assertions require the execution journal.

## 5. Integration issue investigated and resolved

**Symptom:** The first two execution smoke-test attempts failed before calling the Run API. The second attempt reported exit code `124` from the external readiness process after approximately 150 seconds.

**Diagnosis:** While the test was running, manual Kafka group inspection showed stable Runner report/change groups and three active Executor group members. The expected assignments were present:

| Consumer | Observed assignment |
| --- | --- |
| Runner reports | `dfr-review-001-dataflow-report:0` |
| Runner changes | `dfr-review-001-pipeline-changes:0` |
| Executor commands | `dfr-review-001-dataflow-command:0` |
| Executor retry | `dfr-review-001-retry-execution:0` |
| Executor management | `dfr-review-001-dataflow-management-command:0` |

This evidence localized the immediate failure to the readiness verification path rather than demonstrating a broker subscription failure. The exact cause of the external process stall was not established.

**Resolution:** Replaced the smoke test's Bash/Docker/Kafka CLI readiness subprocess with the existing Confluent.Kafka Admin Client dependency. The test now obtains typed group descriptions and checks group stability and expected topic/partition membership using bounded polling. No fixed startup delay, production offset-policy change or new package was needed.

**Result:** The next recorded build completed with zero warnings/errors and the real execution smoke test passed. The original CLI readiness script may still exist in the repository; it is not required by the successful test and its standalone operation is not claimed to be verified.

## 6. Reproduction

Follow the [repository README](../../README.md) to restore/build both solutions, start Kafka and the standalone mock processes, and configure a fresh run ID. The smoke-test file and real-Kafka test-factory option must be present in the checkout.

With the mocks running and the same environment variables set in the test terminal, execute from the `DataFlowRunner/` directory:

```bash
export DFR_KAFKA_SMOKE=1
dotnet build DataFlowRunner.sln --no-restore
dotnet test DataFlowRunner.Integration.Tests/DataFlowRunner.Integration.Tests.csproj \
    --no-build --no-restore \
    --filter 'FullyQualifiedName~KafkaExecutionSmokeTests' \
    --logger 'console;verbosity=detailed'
unset DFR_KAFKA_SMOKE
```

Expected: exactly one selected test passes (not skipped). The Run API succeeds and all five expected nodes eventually reach `Succeeded`. Use the original Runner Kafka transport, not the local-queue test extension. Keep authentication substitutions confined to the test host.

## 7. Additional release checks

The following checks are not part of the confirmed result and should be recorded after execution. They are acceptance criteria, not claimed observations.

| Check | Expected evidence |
| --- | --- |
| Final clean restore/build and regression | Both solutions compile; actual unit/integration/mock pass, fail and skip counts recorded for the submitted commit. |
| Journal validation | One initialization command and one Execute command per expected node; one requested success report per node; all six dependency edges respected. |
| Repeated isolated happy path | Fresh run ID, processes and journal; same successful final states. |
| Failed branch (Executor alias 08) | Node B fails; Join is not dispatched. Record actual downstream states. |
| Table query / row count | Actual typed replies and expected synthetic data through real Kafka request/reply. |
| Cancellation and retry | Expected scripted responses received; Runner's resulting behavior observed and asserted. |
| Timeout and late response | Configured client timeout and observed acknowledgement/late-reply behavior documented in an isolated run. |
| Network/security scenarios | Verified independently if required; no SASL/TLS or ACL test result is claimed here. |
| gRPC migration | Preserve transport-neutral execution expectations and repeat the required E2E suite after migration. |

For journal validation, the expected normal-run inventory is 18 entries: one initialization command, five execution commands, and two publication observations per corresponding report. This is a diagnostic expectation, not a recorded count. Check actual event types and node IDs rather than relying solely on the total. For each dependency, the parent success-report publication request must precede the child's received Execute command. Combine this evidence with Runner's final states; it is not an exactly-once or broker-acknowledgement guarantee.

## 8. Conclusion

The recorded successful run demonstrates that the actual Runner application can retrieve all three Builder data sets over HTTP, initialize and execute a nontrivial pipeline through Kafka, process the Executor's success reports and expose successful final node states. It provides concrete evidence that the primary external-service replacement path works.

The result does not establish compatibility with every operation or fault alias, real authentication, exhaustive failure handling, external Runner HTTP hosting, production durability or exactly-once delivery. Comprehensive Task 3 testing and Task 4 migration remain open.

Before submitting, record the exact Git commit that contains the smoke-test changes, retain the final regression evidence, and ensure the reproduction instructions match the delivered checkout. Do not commit proprietary packages, credentials or sensitive execution journals.



## Task 3 — Complex graph E2E verification

### Locally reported results

| Test | Result |
| --- | --- |
| EnvironmentVerificationTests | PASS |
| RunComplexGraphTests | PASS |
| Complex graph final state | All ten nodes succeeded |


### Final Task 3 verification

- Date: 2026-12-05
- Verification script: scripts/verify-task3.sh
- Overall result: PASS
- Complex graph: 10 nodes, 10 dependencies
- Execution checkpoints: 11
- Complex graph repeated executions: PASS (3/3)
- Final invocation: 1 passed, 0 failed
- Final invocation duration: 1.0224 minutes
- Result directory: artifacts/task3-verification/run-g9iEbR
- Transport: Real Kafka through Wolverine
- Task 4: Outside the current delivery scope

### Scope

The E2E test exercises the public Runner API, standalone
Builder and Executor mocks, and real Kafka communication.

The scenario verifies eleven execution checkpoints,
all ten graph dependencies, message payloads, execution
identifiers and final node states.

### Known limitations

- Real Access Management authentication is not exercised.
- The Executor simulates execution outcomes, not real ETL operations.
- Exactly-once delivery is not guaranteed by the test.
- Kafka rebalance and recovery scenarios are not exhaustively verified.
- Additional failure-path scenarios are deferred.
- gRPC migration is outside the current delivery scope.

### Reproduction

    bash scripts/verify-task3.sh

TRX results and revision information are written to:

    artifacts/task3-verification/

Service logs and execution journals are preserved under:

    /tmp/dfr-e2e/