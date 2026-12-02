#!/usr/bin/env bash

if [[ "${BASH_SOURCE[0]}" == "$0" ]]; then
    echo "Usage: source scripts/local-kafka-env.sh <run-id>" >&2
    exit 1
fi

if [[ $# -ne 1 || ! "$1" =~ ^[a-z0-9-]{1,48}$ ]]; then
    echo "A valid test run ID is required." >&2
    return 1
fi

export AppSettings__Kafka__BootstrapServer="127.0.0.1:9092"

export AppSettings__NodeExecutorEngine__DataFlowExecutionKafkaBootstrap="127.0.0.1:9092"

export AppSettings__Kafka__TopicPrefix="dfr-$1-"

export AppSettings__Kafka__ConsumerGroupId="dfr-$1-executor"

export AppSettings__Kafka__AutoProvision=true

export AppSettings__DataFlowBuilder__BaseUrl="http://127.0.0.1:5000"

printf 'Kafka bootstrap: %s\n' \
    "$AppSettings__Kafka__BootstrapServer"

printf 'Kafka topic prefix: %s\n' \
    "$AppSettings__Kafka__TopicPrefix"

printf 'Executor consumer group: %s\n' \
    "$AppSettings__Kafka__ConsumerGroupId"
