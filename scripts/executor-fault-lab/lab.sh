#!/usr/bin/env bash
set -euo pipefail
here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
compose=(docker compose -p dfr-executor-fault-lab -f "$here/compose.yaml")
admin=127.0.0.1:19092
secure=127.0.0.1:19093
prefix=dfr-lab-
cli() { local tool=$1; shift; timeout 60s "${compose[@]}" exec -T kafka "/opt/kafka/bin/$tool" "$@"; }
prepare() {
    local generated="$here/.generated" certs="$here/.generated/certs"
    if [[ -f "$generated/.ready" ]]; then return; fi
    umask 077
    mkdir -p "$certs"
    chmod 700 "$generated"
    # Container UID may differ: mount the nested directory, not its private host parent.
    chmod 755 "$certs"
    openssl req -x509 -newkey rsa:2048 -nodes -days 7 -subj '/CN=DFR disposable CA' -keyout "$generated/ca.key" -out "$certs/ca.pem"
    openssl req -x509 -newkey rsa:2048 -nodes -days 7 -subj '/CN=Wrong DFR disposable CA' -keyout "$generated/wrong-ca.key" -out "$certs/wrong-ca.pem"
    openssl req -new -newkey rsa:2048 -nodes -subj '/CN=localhost' -keyout "$generated/broker.key" -out "$generated/broker.csr"
    printf '%s\n' 'subjectAltName=DNS:localhost,IP:127.0.0.1' 'extendedKeyUsage=serverAuth' > "$generated/extensions.cnf"
    openssl x509 -req -in "$generated/broker.csr" -CA "$certs/ca.pem" -CAkey "$generated/ca.key" -CAcreateserial -days 7 -sha256 -extfile "$generated/extensions.cnf" -out "$generated/broker.crt"
    { cat "$generated/broker.crt" "$certs/ca.pem"; openssl pkcs8 -topk8 -nocrypt -in "$generated/broker.key"; } > "$certs/broker.pem"
    client_config() {
        local filename=$1 user=$2 password=$3 ca=$4
        cat > "$certs/$filename.properties" <<PROPS
security.protocol=SASL_SSL
sasl.mechanism=PLAIN
sasl.jaas.config=org.apache.kafka.common.security.plain.PlainLoginModule required username="$user" password="$password";
ssl.truststore.type=PEM
ssl.truststore.location=/lab/certs/$ca
ssl.endpoint.identification.algorithm=https
request.timeout.ms=5000
default.api.timeout.ms=15000
PROPS
    }
    client_config valid executor lab-only-executor ca.pem
    client_config bad-password executor intentionally-wrong ca.pem
    client_config denied denied lab-only-denied ca.pem
    client_config reader reader lab-only-reader ca.pem
    client_config nogroup nogroup lab-only-nogroup ca.pem
    client_config bad-ca executor lab-only-executor wrong-ca.pem
    chmod 644 "$certs"/*
    touch "$generated/.ready"
}
provision() {
    local name
    for name in dataflow-command dataflow-report dataflow-management-command retry-execution pipeline-changes probe; do
        cli kafka-topics.sh --bootstrap-server "$admin" --create --if-not-exists --topic "$prefix$name" --partitions 1 --replication-factor 1
    done
    cli kafka-acls.sh --bootstrap-server "$admin" --add --allow-principal User:executor --operation Read --operation Write --operation Describe --topic "$prefix" --resource-pattern-type prefixed
    cli kafka-acls.sh --bootstrap-server "$admin" --add --allow-principal User:executor --operation Read --group "$prefix" --resource-pattern-type prefixed
    cli kafka-acls.sh --bootstrap-server "$admin" --add --allow-principal User:executor --operation IdempotentWrite --cluster
    for user in reader nogroup; do
        cli kafka-acls.sh --bootstrap-server "$admin" --add --allow-principal "User:$user" --operation Read --operation Describe --topic "$prefix" --resource-pattern-type prefixed
    done
    cli kafka-acls.sh --bootstrap-server "$admin" --add --allow-principal User:reader --operation Read --group "$prefix" --resource-pattern-type prefixed
}
expect_failure() {
    local label=$1 config=$2 pattern=$3 output rc=0
    output=$(cli kafka-topics.sh --bootstrap-server "$secure" --command-config "/lab/certs/$config.properties" --describe --topic "${prefix}probe" 2>&1) || rc=$?
    if (( rc == 0 )) || ! grep -Eiq "$pattern" <<< "$output"; then
        printf 'FAIL: %s (exit %s)\n%s\n' "$label" "$rc" "$output" >&2
        return 1
    fi
    printf 'PASS: %s (broker/client error observed)\n' "$label"
}
require_error() {
    local label=$1 pattern=$2 output=$3
    if ! grep -Eiq "$pattern" <<< "$output"; then
        printf 'FAIL: %s (expected error not observed)\n%s\n' "$label" "$output" >&2
        return 1
    fi
    printf 'PASS: %s (broker/client error observed)\n' "$label"
}
verify() {
    cli kafka-topics.sh --bootstrap-server "$secure" --command-config /lab/certs/valid.properties --describe --topic "${prefix}probe"
    local message="probe-$(date +%s)-$$"
    # Unique group and marker; match the new marker, not an earlier retained message.
    printf '%s\n' "$message" | cli kafka-console-producer.sh --bootstrap-server "$secure" --producer.config /lab/certs/valid.properties --topic "${prefix}probe" --sync --producer-property delivery.timeout.ms=15000 --producer-property request.timeout.ms=5000
    local output rc=0
    output=$(cli kafka-console-consumer.sh --bootstrap-server "$secure" --consumer.config /lab/certs/valid.properties --topic "${prefix}probe" --group "${prefix}probe-$(date +%s)-$$" --from-beginning --timeout-ms 5000 2>&1) || rc=$?
    if ! grep -Fxq "$message" <<< "$output"; then printf 'FAIL: secured produce/consume (exit %s)\n%s\n' "$rc" "$output" >&2; return 1; fi
    printf 'PASS: secured produce/consume\n'
    expect_failure 'invalid password' bad-password 'SaslAuthenticationException|authentication failed|invalid credentials'
    expect_failure 'valid credentials without topic ACL' denied 'TopicAuthorizationException|topic authorization|not authorized to access topics'
    expect_failure 'untrusted CA' bad-ca 'SSLHandshakeException|PKIX|certificate|SSL handshake failed'
    # Console clients sometimes log an exception but exit zero. Require specific error evidence.
    local group_output write_output create_output
    group_output=$(cli kafka-console-consumer.sh --bootstrap-server "$secure" --consumer.config /lab/certs/nogroup.properties --topic "${prefix}probe" --group "${prefix}denied-group-$$" --from-beginning --timeout-ms 5000 2>&1) || true
    require_error 'group ACL denied' 'GroupAuthorizationException|not authorized to access group|group authorization' "$group_output"
    write_output=$(printf '%s\n' "denied-write-$$" | cli kafka-console-producer.sh --bootstrap-server "$secure" --producer.config /lab/certs/reader.properties --topic "${prefix}probe" --sync --producer-property enable.idempotence=false --producer-property delivery.timeout.ms=15000 --producer-property request.timeout.ms=5000 2>&1) || true
    require_error 'write ACL denied' 'TopicAuthorizationException|not authorized to access topics|topic authorization' "$write_output"
    create_output=$(cli kafka-topics.sh --bootstrap-server "$secure" --command-config /lab/certs/valid.properties --create --topic "${prefix}create-denied-$(date +%s)-$$" --partitions 1 --replication-factor 1 2>&1) || true
    require_error 'topic creation ACL denied' 'TopicAuthorizationException|ClusterAuthorizationException|authorization failed|not authorized' "$create_output"
}
case ${1:-} in
    start) prepare; "${compose[@]}" up -d --wait --wait-timeout 180; provision ;;
    verify) verify ;;
    stop|pause|unpause) "${compose[@]}" "$1" kafka ;;
    resume) "${compose[@]}" start kafka ;;
    down) "${compose[@]}" down --remove-orphans ;;
    logs) "${compose[@]}" logs --tail 100 kafka ;;
    *) echo "Usage: $0 {start|verify|stop|resume|pause|unpause|logs|down}" >&2; exit 2 ;;
esac
