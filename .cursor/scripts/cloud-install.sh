#!/usr/bin/env bash
# Cloud Agent install phase: restore tools/packages and build the solution.
# Runs after checkout. Idempotent and must terminate (no long-running processes).
set -euo pipefail

export PATH="/usr/local/dotnet:${PATH}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$repo_root"

echo "==> dotnet SDK: $(dotnet --version)"

# Local tool manifest (dotnet-ef).
dotnet tool restore

# Restore + build the whole solution (Domain, Application, Infrastructure, Host, tests, tools).
dotnet restore DebtorsBot.slnx
dotnet build DebtorsBot.slnx -c Release --no-restore

echo "==> install complete"
