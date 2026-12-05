#!/usr/bin/env bash

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."

ROOT="$PWD"

E2E_PROJECT="DataFlowRunner/DataFlowRunner.EndToEnd.Tests/DataFlowRunner.EndToEnd.Tests.csproj"

BINARIES="$ROOT/artifacts/e2e/binaries"

mkdir -p "$ROOT/artifacts/task3-verification"

RESULTS="$(mktemp -d \
    "$ROOT/artifacts/task3-verification/run-XXXXXX")"

echo "Verification artifacts: $RESULTS"

git rev-parse HEAD > "$RESULTS/revision.txt"

git status --short > "$RESULTS/git-status.txt"

dotnet --info > "$RESULTS/dotnet-info.txt"

unset DFR_KAFKA_SMOKE

export DFR_E2E_REPOSITORY_ROOT="$ROOT"

echo "=== 1. Restore ==="

dotnet restore mocks/Mocks.sln \
    --configfile NuGet.Config

dotnet restore DataFlowRunner/DataFlowRunner.sln \
    --configfile NuGet.Config

dotnet restore "$E2E_PROJECT" \
    --configfile NuGet.Config

echo "=== 2. Mock regression ==="

dotnet build mocks/Mocks.sln --no-restore

dotnet test mocks/Mocks.sln \
    --no-build \
    --no-restore \
    --logger trx \
    --results-directory "$RESULTS/mocks"

echo "=== 3. Runner regression ==="

(
    cd DataFlowRunner

    dotnet build DataFlowRunner.sln --no-restore

    dotnet test DataFlowRunner.sln \
        --no-build \
        --no-restore \
        --logger trx \
        --results-directory "$RESULTS/runner"
)

echo "=== 4. Start Kafka ==="

docker compose up -d \
    --wait \
    --wait-timeout 180 \
    kafka

echo "=== 5. Prepare service binaries ==="

dotnet build \
    DataFlowRunner/DataFlowRunner/DataFlowRunner.csproj \
    -c Debug \
    --no-restore \
    -o "$BINARIES/runner"

dotnet build \
    mocks/DataFlowBuilder.Mock/DataFlowBuilder.Mock.csproj \
    -c Debug \
    --no-restore \
    -o "$BINARIES/builder"

dotnet build \
    mocks/NodeExecutorEngine.Mock/NodeExecutorEngine.Mock.csproj \
    -c Debug \
    --no-restore \
    -o "$BINARIES/executor"

echo "=== 6. Complete E2E suite ==="

dotnet build "$E2E_PROJECT" --no-restore

dotnet test "$E2E_PROJECT" \
    --no-build \
    --no-restore \
    --logger trx \
    --logger "console;verbosity=detailed" \
    --results-directory "$RESULTS/e2e"

echo "=== 7. Repeat complex graph test ==="

for attempt in 2 3; do

    echo "Complex graph execution $attempt/3"

    dotnet test "$E2E_PROJECT" \
        --no-build \
        --no-restore \
        --filter FullyQualifiedName~RunComplexGraphTests \
        --logger trx \
        --logger "console;verbosity=detailed" \
        --results-directory "$RESULTS/repeat-$attempt"

done

echo "TASK 3 VERIFICATION PASSED"

echo "Results: $RESULTS"
