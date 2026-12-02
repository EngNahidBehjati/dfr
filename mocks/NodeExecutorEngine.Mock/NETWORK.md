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

Available Security keys: `Protocol`, `SaslMechanism`, `SaslUsername`, `SaslPassword`, `SslCaLocation`, `SslCertificateLocation`, `SslKeyLocation`, `SslKeyPassword`. Protocol/mechanism names must be Confluent.Kafka enum names. `AutoProvision` defaults to true; when false, provision the topics and grant the relevant Kafka permissions out of band. Do not disable TLS certificate verification. Use a valid secure configuration as the control, then independently change the password, CA, or topic ACL. No secured broker profile or successful broker verification is claimed in this package.
