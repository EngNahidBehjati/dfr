#!/usr/bin/env bash

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."

prefix="${AppSettings__Kafka__TopicPrefix:?Load local-kafka-env.sh first}"

executor_group="${AppSettings__Kafka__ConsumerGroupId:?Consumer group is required}"

kafka_groups() {
    timeout 10s docker compose exec -T kafka \
        /opt/kafka/bin/kafka-consumer-groups.sh \
        --bootstrap-server kafka:19092 \
        "$@"
}

has_assignment() {
    local group="$1"
    local topic="$2"
    local description

    description="$(
        kafka_groups --describe \
            --group "$group" \
            --offsets 2>/dev/null
    )" || return 1

    awk -v group="$group" -v topic="$topic" '
        $1 == group &&
        $2 == topic &&
        $3 == "0" &&
        NF >= 9 &&
        $7 != "-" {
            found = 1
        }
        END {
            exit !found
        }
    ' <<< "$description"
}

group_is_stable() {
    local group="$1"
    local description

    description="$(
        kafka_groups --describe \
            --group "$group" \
            --state 2>/dev/null
    )" || return 1

    awk -v group="$group" '
        $1 == group &&
        $(NF - 1) == "Stable" &&
        $NF > 0 {
            found = 1
        }
        END {
            exit !found
        }
    ' <<< "$description"
}

deadline=$((SECONDS + 120))

while (( SECONDS < deadline )); do

    if group_is_stable "$executor_group" &&
       has_assignment "$executor_group" "${prefix}dataflow-command"
    then
        groups="$(kafka_groups --list 2>/dev/null)" || groups=""

        while IFS= read -r group; do

            case "$group" in

                dataflow-report-consumer-*)

                    if group_is_stable "$group" &&
                       has_assignment "$group" "${prefix}dataflow-report"
                    then
                        echo "Runner and Executor assignments observed."
                        exit 0
                    fi
                    ;;
            esac

        done <<< "$groups"
    fi

    sleep 2
done

echo "Kafka consumer readiness check FAILED." >&2

exit 1
