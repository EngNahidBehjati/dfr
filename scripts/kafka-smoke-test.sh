#!/usr/bin/env bash

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."

if ! docker info > /dev/null 2>&1; then
    printf 'Error: Docker daemon is unavailable or inaccessible.\n' >&2
    printf 'Verify that Docker is running and your user has access.\n' >&2

    exit 1
fi

topic="dfr-smoke-$(date +%s)-$$-${RANDOM}"
expected_message="message-${topic}"

bootstrap_server="kafka:19092"

kafka_cli() {
    local tool="$1"
    shift

    printf 'Kafka CLI: %s' "$tool" >&2
    printf ' %q' "$@" >&2
    printf '\n' >&2

    timeout 60s docker compose exec -T kafka \
        "/opt/kafka/bin/${tool}" \
        --bootstrap-server "${bootstrap_server}" \
        "$@"
}
cleanup() {
    if ! kafka_cli kafka-topics.sh \
        --delete \
        --if-exists \
        --topic "${topic}" > /dev/null; then

        printf 'Warning: Could not delete topic %s\n' \
            "${topic}" >&2
    fi
}

trap cleanup EXIT

printf 'Creating test topic: %s\n' "${topic}"

kafka_cli kafka-topics.sh \
    --create \
    --topic "${topic}" \
    --partitions 1 \
    --replication-factor 1

printf 'Producing message: %s\n' "${expected_message}"

printf '%s\n' "${expected_message}" | \
    kafka_cli kafka-console-producer.sh \
        --topic "${topic}" \
        --producer-property acks=all \
        --producer-property request.timeout.ms=10000 \
        --producer-property delivery.timeout.ms=20000 \
        --producer-property max.block.ms=15000

printf 'Consuming message...\n'

actual_message="$(
    kafka_cli kafka-console-consumer.sh \
        --topic "${topic}" \
        --partition 0 \
        --from-beginning \
        --max-messages 1 \
        --timeout-ms 30000
)"

if [[ "${actual_message}" != "${expected_message}" ]]; then
    printf 'Kafka smoke test FAILED.\n' >&2
    printf 'Expected: %s\n' "${expected_message}" >&2
    printf 'Actual:   %s\n' "${actual_message}" >&2

    exit 1
fi

printf 'Kafka smoke test PASSED.\n'
