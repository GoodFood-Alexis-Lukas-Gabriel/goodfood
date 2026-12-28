#!/usr/bin/env bash
# Build and test one module with the commands of its stack.
#
# Usage, from the repository root: build-and-test.sh <path> <type>
# Both values come from detect-modules.sh.
#
# GitHub Actions (.github/workflows/ci.yml) and Jenkins (infra/jenkins/Jenkinsfile)
# both run this script, so a module is tested the same way on the two platforms.
# Each of them provides the tools first: JDK, .NET SDK, Node or uv.
#
# Both read the .NET test results in TestResults/*.trx: change this folder or this
# format in ci.yml and in the Jenkinsfile too.
set -euxo pipefail

module_path="$1"
module_type="$2"

cd "$module_path"
case "$module_type" in
  maven)
    mvn -B --no-transfer-progress verify ;;
  gradle)
    chmod +x ./gradlew && ./gradlew --no-daemon build ;;
  dotnet)
    dotnet restore
    dotnet build --no-restore -c Release
    dotnet test --no-build -c Release --logger "trx;LogFileName=test-results.trx" --results-directory TestResults ;;
  node)
    # --ignore-scripts: never run a dependency's install script, only unpack it.
    npm ci --ignore-scripts
    npm run lint --if-present
    npm test --if-present
    npm run build --if-present ;;
  python)
    # --no-build: never run a dependency's setup script, only install prebuilt wheels.
    uv sync --locked --no-build
    uv run --locked --no-build ruff check .
    uv run --locked --no-build pytest --junitxml=test-results/pytest.xml --cov --cov-report=xml:coverage/coverage.xml ;;
  *)
    echo "Unknown module type: $module_type" >&2
    exit 1 ;;
esac
