# Mock executor scenario reference

Run the mock normally once. No admin API or restart is needed to select the built-in scenarios. The ordinary ComplexPipeline ID succeeds by default; aliases are `a6000000-0000-4000-8000-` followed by the 12-digit number below. Every alias uses ComplexPipeline's original node IDs and versions 1/2. For node-specific cases, Node B is `a1000000-0000-4000-8000-000000000014`, Node A is `a1000000-0000-4000-8000-000000000012`. Send valid Run API inputs for version 1, and use the actual execution ID for later operations. Builder itself has independent failure IDs prefixed `a500`.

| Alias number | Trigger | Behavior |
|---:|---|---|
| 01 | Initialize | Failure report |
| 02 | Initialize | Application access denied |
| 03 | Initialize | Processor unavailable/inaccessible |
| 04 | Initialize | Success report delayed 5 s |
| 05 | Initialize | Internally initialized, report dropped |
| 06 | Initialize | Duplicate successful report |
| 07 | Initialize | Wrong graph correlation ID |
| 08 | Execute B | Failure report |
| 09 | Execute B | Invalid configuration failure (scripted, not validation) |
| 10 | Execute B | Invalid dynamic parameters failure (scripted) |
| 11 | Execute B | Application access denied |
| 12 | Execute B | Processor unavailable |
| 13 | Execute B | Completion delayed 5 s |
| 14 | Execute B | Internally completed, report dropped |
| 15 | Execute B | Duplicate success report |
| 16 | Execute B | Wrong NodeId |
| 17 | Execute B | Wrong GraphExecutionId |
| 18 | Execute B | Graph state lost, GraphInitializationNotRequestedReport |
| 19 | Execute B | Command received but ignored, no report/state change |
| 20 | Execute B, then Cancel B while pending | 10 s execution allows successful cancellation |
| 21 | Execute B, then Cancel B while pending | Cancellation failure, execution remains active |
| 22 | Execute B, then Cancel B while pending | Cancellation succeeds internally, report dropped |
| 23 | Execute B, then Cancel B while pending | Deliberate late completion after cancellation |
| 24 | Execute B, then Cancel B while pending | Cancellation report delayed 5 s |
| 25 | Execute B, then Dispose while pending | Graph removed, pending completion suppressed |
| 26 | Table query / count | Empty rows / zero count |
| 27 | Table query / count | Failure with GraphExecutionError |
| 28 | Table query / count | Application access denied |
| 29 | Table query / count | 10 s hold with no typed reply; requires a shorter client timeout |
| 30 | Retry | Unsuccessful report |
| 31 | Retry | Application access denied |
| 32 | Retry | 10 s hold with no typed reply; requires a shorter client timeout |
| 33 | Table query / count | Delayed success (5 s) |
| 34 | Retry | Delayed success (5 s) |
| 35 | Execute B | Deliberately malformed failure report missing Error |
| 36 | Initialize | Command ignored; Execute later reports missing initialization |
| 37 | Execute A and B | A takes 5 s, B takes 0.5 s; out-of-order completion possible |
| 38 | ChangeProcessor, then Execute | Processor marked unavailable; subsequent execute fails |
| 39 | Dispose | Ignored; retained graph state |
| 40 | Cancel | Application access denied |
| 41 | Initialize | Duplicate failure report |
| 42 | Execute B | Failure internally, report dropped |
| 43 | Execute B | Duplicate failure report |
| 44 | Execute B, Cancel B | Failed cancellation without Error (fault injection) |
| 45 | Execute B, Cancel B | Duplicate successful cancellation report |
| 46 | Query / count | Failure without Error (fault injection) |
| 47 | Query / count | Success without Rows / RowCount (fault injection) |
| 48 | Query / count | Wrong PortId (fault injection) |
| 49 | Retry | Failed reply with null ErrorMessage |
| 50 | Retry | Successful reply without NewDataFlowExecutionId |
| 51 | Execute B, management CancelExecution | Ignore management command, B remains active |
| 52 | Execute B, management CancelExecution | Scripted refusal, no management reply contract |

All operations not targeted by a scenario follow default behavior. Normal queries return two synthetic rows or a count of 2. Cancel without an active node is idempotent, Initialize can be repeated, a completed node may be executed again, and Dispose can be repeated. Default behavior does not enforce a real user's permissions; only explicit authorization scenarios/rules do. Initializer failures can be followed by GraphInitializationNotRequestedReport if Runner sends Execute before receiving success. Current Runner initialization handler only tracks success, so no additional failure state is guaranteed. Current Runner cancel handler records cancellation even when IsSucceeded is false. Use these cases to test the actual Runner behavior rather than assuming it is correct.

## Custom rules (no recompilation)

Add a `MockExecutor` section to the Executor's existing appsettings.json, or provide equivalent `MockExecutor__Rules__0__...` environment variables at startup. Rules are keyed by actual graph execution ID, operation and optional NodeId. A node-specific rule takes precedence over a graph-wide rule. A configured rule with the exact same key overrides a built-in rule. Multiple different keys can coexist. This is a startup configuration, not a mutable admin endpoint.

```json
{
  "MockExecutor": {
    "EnableManagementHandlers": true,
    "Rules": [
      {
        "GraphId": "a1000000-0000-4000-8000-000000000001",
        "NodeId": "a1000000-0000-4000-8000-000000000014",
        "Operation": "Execute",
        "Outcome": "Failure",
        "DelayMs": 1500,
        "Delivery": "Duplicate",
        "ErrorMessage": "Simulated SQL execution failed.",
        "StackTrace": "Simulated stack trace"
      }
    ]
  }
}
```

Use a new/isolated execution or prefix for rules that intentionally produce bad reports. `ExpectedUserId` (optional GUID) converts the operation outcome to Unauthorized when the supplied command UserId differs. It is an application simulation, not authentication. `CancelExecution` does not carry a user ID and cannot use this check. `ErrorMessage` and `StackTrace` can be empty or custom; omitted fields use a default synthetic message. IDs may be selected for valid historical nodes as well as current nodes.

| Setting | Values |
|---|---|
| Operation | Initialize, Execute, Cancel, Dispose, ChangeProcessor, Query, RowCount, Retry, CancelExecution |
| Outcome | Success, Failure, Unauthorized, ProcessorUnavailable, InvalidConfiguration, InvalidDynamicParameters, NotInitialized (Execute only), Empty (Query/RowCount only) |
| Delivery | Normal, DropCommand, DropReport, Duplicate, WrongGraphId, WrongNodeId (node-bearing operations), WrongPortId (query/count), MissingError (failed report), MissingData (successful query/count/retry) |
| DelayMs | 0–600000 milliseconds |
| AllowLateCompletion | true/false; only for delayed Execute with a node completion |
| ExpectedUserId | Optional required user ID for this scripted operation |
| ErrorMessage, StackTrace | Optional custom error text |

Some combinations are intentionally rejected (for example a reply fault on a fire-and-forget Dispose/ChangeProcessor/CancelExecution command). Delay on async operations schedules an in-memory local ReportPlan; query and retry delays await inside the inline handler to preserve reply correlation. DropCommand means the message reached the mock and was ignored; it does not simulate failure to reach Kafka. Dropping a reply with no delay can produce a Wolverine failure acknowledgement rather than a timeout. Set a delay above the client's timeout for timeout scenarios. Cancellation of an existing attempt succeeds only while it is pending.
Once report publication has been claimed, cancellation is rejected.
Management cancellation affects pending attempts only.
Cancellation of a nonexistent attempt remains idempotent.

A successful execution report and a failed cancellation report may
both be observed. Deliberate late completion remains supported
through AllowLateCompletion.

Cancellation does not retract a report already submitted to
the messaging transport. Full fault Cartesian product is neither meaningful nor claimed.

Duplicate configured rules for the same graph/operation/node now fail fast; one configured rule can still replace the corresponding built-in. Access denial takes precedence over successful-reply MissingData. Scenarios 51/52 both retain active work; no distinct unauthorized management reply is invented.

## Timeout Test Configuration

Timeout scenarios must run in an isolated test environment.

Configure Runner with:

- TableQueryInvokeTimeoutInSeconds: 3
- RetryExecutionInvokeTimeoutInSeconds: 3

Scenarios 29 and 32 suppress the reply after a 10-second delay.

Scenarios 33 and 34 prepare a reply after a 5-second delay.
They can be used to observe both successful delayed responses
and responses arriving after the client's timeout.

These scenarios intentionally occupy the inline handler
for a bounded period.

They do not model the internal scheduling algorithm of the
real NodeExecutorEngine.

With the default Runner timeouts, scenarios 29 and 32 do not
guarantee a client-side timeout. Wolverine may produce a
failure acknowledgement when the handler returns no reply.