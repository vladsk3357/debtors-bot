#!/usr/bin/env bash
# Cloud Agent start phase: bring up per-boot runtime dependencies.
# Starts the Docker daemon (nested-container friendly), launches the SQL Server
# container used by the app and Testcontainers, and ensures the dev database exists.
# Idempotent: tolerates re-runs and an already-running daemon/container. Must return.
set -euo pipefail

export PATH="/usr/local/dotnet:${PATH}"

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$repo_root"

# Throwaway local dev password (matches .env.example convention; not a production secret).
export MSSQL_SA_PASSWORD="${MSSQL_SA_PASSWORD:-Dev_strong_Password1}"

echo "==> Ensuring Docker daemon is running"
if ! docker info >/dev/null 2>&1; then
  # Run as root: clear any stale (possibly unwritable/baked) log, then detach dockerd
  # with setsid into its own session so it survives this script returning.
  sudo bash -c 'rm -f /tmp/dockerd.log; setsid dockerd >/tmp/dockerd.log 2>&1 </dev/null &'
  for _ in $(seq 1 30); do
    docker info >/dev/null 2>&1 && break
    sleep 1
  done
fi
# Allow the agent user to talk to the daemon without sudo.
sudo chmod 666 /var/run/docker.sock 2>/dev/null || true
docker info >/dev/null 2>&1 && echo "==> Docker is up: $(docker --version)"

echo "==> Starting SQL Server (docker compose)"
docker compose up -d sqlserver

echo "==> Waiting for SQL Server to become healthy"
cid="$(docker compose ps -q sqlserver)"
for _ in $(seq 1 40); do
  status="$(docker inspect --format '{{.State.Health.Status}}' "$cid" 2>/dev/null || echo starting)"
  echo "    sqlserver health: ${status}"
  [ "$status" = "healthy" ] && break
  sleep 5
done

echo "==> Ensuring 'debtorsbot' database exists"
docker exec "$cid" /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C \
  -Q "IF DB_ID('debtorsbot') IS NULL CREATE DATABASE debtorsbot;"

echo "==> start complete. Run the bot with:"
echo "    ConnectionStrings__SqlServer='Server=localhost,1433;Database=debtorsbot;User Id=sa;Password=${MSSQL_SA_PASSWORD};TrustServerCertificate=True' \\"
echo "    Telegram__BotToken=<your BotFather token> dotnet run --project src/DebtorsBot.Host"
