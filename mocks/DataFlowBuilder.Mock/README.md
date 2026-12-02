# DataFlowBuilder Mock

A standalone ASP.NET Core service that simulates the HTTP
contracts consumed by DataFlowRunner.

## Requirements

- .NET 8 SDK

## Build and run

Run the following commands from the repository root:

```bash
dotnet restore mocks/Mocks.sln --configfile NuGet.Config
dotnet build mocks/Mocks.sln --no-restore
dotnet run \
    --project mocks/DataFlowBuilder.Mock/DataFlowBuilder.Mock.csproj \
    --no-build \
    -- --urls http://127.0.0.1:5000
```

## Supported endpoints

| Method | Path |
|--------|------|
| GET | `/api/v2/pipelines/{pipelineId}/topology` |
| POST | `/api/v1/state/{pipelineId}/config` |
| POST | `/api/v1/pipelines/{pipelineId}/simple-variables` |

## Sample pipeline

- Pipeline ID: `10000000-0000-4000-8000-000000000001`
- Pipeline version: `1`

The sample graph contains two connected nodes.

| Node | ID | Version |
|------|----|---------|
| Source | `20000000-0000-4000-8000-000000000001` | 10 |
| Destination | `20000000-0000-4000-8000-000000000002` | 20 |
| Change | a4000000-0000-4000-8000-000000000001 | 1, 2 |


The destination node defines two dynamic parameters:

| Name | Type | Required | List | Default |
|------|------|----------|------|---------|
| minimum_age | INTEGER | Yes | No | null |
| countries | TEXT | No | Yes | Germany, France |



## Example request

```bash
curl -i \
"http://127.0.0.1:5000/api/v2/pipelines/10000000-0000-4000-8000-000000000001/topology?version=1"
```

## Tests

```bash
dotnet test mocks/Mocks.sln \
    --collect:"XPlat Code Coverage"
```

Compatibility tests are located in the original Runner integration
test project under `MockServices`.

These tests start the mock using Kestrel on a dynamically assigned
loopback port and exercise the real Runner Refit interfaces.

## Limitations

- Intended exclusively for development and testing.
- Authentication cookies are not validated.
- Fixture data is deterministic and stored in memory.
- Only one sample pipeline is currently available.
- Error responses follow mock-specific policies.
- Plugin configurations are sample payloads, not executable
  plugin implementations.
- The mock does not implement the complete real Builder API

### Fault simulation

Fault simulation is disabled by default.

The following configuration keys control simulated failures:

- `MockBuilder:Faults:Topology`
- `MockBuilder:Faults:TopologyWithoutVersion`
- `MockBuilder:Faults:Configuration`
- `MockBuilder:Faults:DynamicParameters`
- `MockBuilder:Faults:PipelineId`
- `MockBuilder:Faults:DelayMs`

Supported fault modes:

- None
- BadRequest
- Unauthorized
- Forbidden
- NotFound
- InternalServerError
- ServiceUnavailable
- Delay
- InvalidJson
- MissingFields
- EmptyBody
- NullBody
- InvalidContentType
- ConnectionAbort

Faults are configured at application startup.

When PipelineId is omitted, the configured fault applies
to all matching requests.

This service simulates external Builder behavior for local
development and testing. It is not a production replacement..
