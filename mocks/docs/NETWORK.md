# Kafka transport and security fault verification

Do not return HTTP 401/503 from Kafka handlers. The real NodeExecutorEngine wire contracts are message-based, with `GraphExecutionError` for application failures. Network and Kafka security errors occur before the command/report reaches its handler. The existing Kafka compose configuration is plaintext; it cannot genuinely produce a SASL credential or ACL rejection. Keep the two classes of faults separate.

## Local verification matrix

Use a disposable local Kafka broker, isolated prefix and fresh consumer group. Do not run these commands against shared or production systems. Start a healthy baseline first, including verified consumer readiness, and send a Runner request. Capture the Runner/Executor logs and the actual observed result; do not assume immediate failure because the Kafka client can retry or buffer sends.

| Case | How to exercise | What it proves |
|---|---|---|
| Broker down / connection refused | `docker compose stop kafka`, then invoke Runner | Actual unavailable Kafka; error timing depends on client delivery/metadata timeout |
| Recovery | `docker compose start kafka`, wait for health AND group assignment | Reconnection, replay or missed reports; not necessarily automatic end-to-end recovery |
| Temporary interruption | `docker compose pause kafka`, then `docker compose unpause kafka` | Real interruption; client may retry |
| Bad bootstrap / DNS | Start one service with `--AppSettings:Kafka:BootstrapServer=127.0.0.1:19992` or a nonexistent test DNS name | Connection/metadata fault; account for Runner's NodeExecutorEngine-specific bootstrap override |
| Executor unavailable | Stop the Executor process but keep broker running; send an execution request | Accepted commands may remain queued; no execution report until consumption resumes |
| Topic mismatch | Start Executor with an intentionally different TopicPrefix | Broker available but no matching consumer/report route |
| Command ignored / report omitted | Alias 19 / 14 | Deterministic handler-level loss simulation, not a broken socket |
| Delay / out-of-order / duplicate | Aliases 13, 37, 15 | Deterministic report timing/duplication; Wolverine/broker may add additional delay |
| Wrong correlation / missing error | Aliases 16, 17, 35 | Typed message fault, not malformed Kafka envelope |
| Real broker redelivery | Interrupt/restart a consumer in an isolated run; examine offsets and IDs | Actual delivery semantics; no exactly-once claim |
| Invoke timeout | Alias 29/32 or disable the responder | Query/Retry timeout path (verify configured client timeout and response/ack behavior) |
| Malformed JSON or unknown MessageIdentity | Inject a record with corrupted payload or message-type header into the isolated test topic | Deserialization/dispatch behavior (not a domain report) |
| Wrong protocol/TLS handshake | Use SSL/SASL_SSL client against the plaintext test listener or use an untrusted CA on a TLS-enabled test listener | Protocol/handshake failure; a plaintext mismatch is not a SASL credential rejection |
| Invalid SASL credentials | Secured test listener, valid protocol/mechanism, wrong password/user | Genuine broker authentication failure |
| Kafka ACL denied | Valid credential without Read/Write/Describe/Group access on the isolated topic | Genuine broker authorization failure |
| Topic provisioning denied | Restricted admin rights and missing topics with AutoProvision=true | Startup/provisioning failure; distinct from execution error |
| User/processor denied | Aliases 2, 3, 11, 12, 28, 31, 40 or configured ExpectedUserId | Scripted application-level access refusal, not verification of AM or Kafka credentials |

Raw fault injection: Wolverine 5.9.1 uses Kafka record headers such as `id`, `message-type`, `content-type`, `conversation-id`, `correlation-id`, `reply-uri`, `reply-requested`, and `is-response`. For a faithful reproduction, first capture an actual record from the disposable report/command topic and preserve its envelope headers while changing only the field/payload being tested. Do not simply send JSON with no Wolverine headers and assume it reached a handler. The exact headers were verified from `EnvelopeConstants.cs` and `KafkaEnvelopeMapper.cs` at tag V5.9.1; no raw-message injection was executed here.

## Optional secured broker settings for the mock

The new KafkaMessaging configuration applies security settings to producer, consumer, and admin client; per-topic consumer configuration re-applies them because Wolverine 5.9.1 replaces transport-level ConsumerConfig when ConfigureConsumer is used. Use only a secured disposable broker whose listener, credentials and ACLs you control. The baseline Runner currently configures only bootstrap/topic settings, not SASL/TLS options; authenticating both parties on the same secured listener requires a compatible Runner client configuration. That production-side change is not included in this mock-only update. No token expiry or password validation can be inferred from `UserId`; user login/authentication belongs to the Runner/AM/Builder contracts, not these Kafka reports.

Example environment variables (replace placeholders using your local secret management; never commit secrets):

```bash
export AppSettings__Kafka__Security__Protocol=SaslSsl
export AppSettings__Kafka__Security__SaslMechanism=ScramSha256
export AppSettings__Kafka__Security__SaslUsername='<test-user>'
# Set AppSettings__Kafka__Security__SaslPassword securely in the environment.
export AppSettings__Kafka__Security__SslCaLocation='/path/to/test-ca.pem'
export AppSettings__Kafka__AutoProvision=false
```

Available Security keys: `Protocol`, `SaslMechanism`, `SaslUsername`, `SaslPassword`, `SslCaLocation`, `SslCertificateLocation`, `SslKeyLocation`, `SslKeyPassword`. Protocol/mechanism names must be Confluent.Kafka enum names. `AutoProvision` defaults to true; when false, provision the topics and grant the relevant Kafka permissions out of band. Do not disable TLS certificate verification. Use a valid secure configuration as the control, then independently change the password, CA, or topic ACL. The optional secured broker profile below is supplied, but successful broker verification has not been established.

## Disposable secured broker lab (added in the completion review)

This is an optional isolated environment, separate from the existing root Compose file. It requires Docker Compose v2, Bash, GNU timeout and OpenSSL. Copy `scripts/executor-fault-lab/` into the repository. It uses the same Apache Kafka 4.1.2 image as the existing local setup, with distinct host ports, generated short-lived local certificates and intentionally public, test-only credentials. Do not deploy it or expose the listeners externally. The plaintext admin listener is deliberately a superuser path; the secure listener enforces authentication and ACLs.

```bash
bash scripts/executor-fault-lab/lab.sh start
bash scripts/executor-fault-lab/lab.sh verify
```

`verify` first requires a successful secure produce/consume control, then checks broker/client error evidence for bad SASL credentials, a valid principal without topic access, an untrusted CA, consumer-group authorization, write authorization and topic creation authorization. It does not start Runner or Executor. No success is assumed from a failed exit code alone. These commands have not been executed against a broker in the authoring environment.

To use this lab with the unmodified Runner, run Runner against `127.0.0.1:19092` (plaintext) and Executor against `127.0.0.1:19093` (SASL_SSL). Both must use `dfr-lab-` as TopicPrefix. The lab provisions all five Runner topics plus a probe topic. From the repository root:

```bash
export AppSettings__Kafka__Security__Protocol=SaslSsl
export AppSettings__Kafka__Security__SaslMechanism=Plain
export AppSettings__Kafka__Security__SaslUsername=executor
export AppSettings__Kafka__Security__SaslPassword=lab-only-executor
export AppSettings__Kafka__Security__SslCaLocation="$PWD/scripts/executor-fault-lab/.generated/certs/ca.pem"
export AppSettings__Kafka__AutoProvision=false
dotnet run --project mocks/NodeExecutorEngine.Mock/NodeExecutorEngine.Mock.csproj --no-build --no-restore -- --AppSettings:Kafka:BootstrapServer=127.0.0.1:19093 --AppSettings:Kafka:TopicPrefix=dfr-lab- --AppSettings:Kafka:ConsumerGroupId=dfr-lab-executor
```

Use the valid setup as a control before changing a password, trust CA, or principal. A Runner request on the plaintext listener can still be accepted when the secure Executor cannot authenticate or consume; that is not an HTTP authorization rejection by Runner. The security lab checks the secure Executor-to-broker boundary, not a secure Runner-to-broker connection. Avoid replaying stale records by tearing down the disposable lab between independent runs. Runner still needs its report consumer assigned before sending commands. Deliberate bad credentials may prevent startup or trigger retries; capture logs rather than expecting a specific synchronous response.

```bash
bash scripts/executor-fault-lab/lab.sh pause
bash scripts/executor-fault-lab/lab.sh unpause
bash scripts/executor-fault-lab/lab.sh stop
bash scripts/executor-fault-lab/lab.sh resume
bash scripts/executor-fault-lab/lab.sh down
```

When finished, unset the security environment variables before using the original plaintext broker. Generated credentials and private keys are ignored by Git. If certificates expire, bring the lab down, remove only `scripts/executor-fault-lab/.generated/`, and start again to regenerate them. The generated broker key is readable inside this disposable lab; never use real secrets here.
