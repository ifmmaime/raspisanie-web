#!/usr/bin/env bash
set -euo pipefail

# Пароль действует только для контейнера этого запуска.
POSTGRES_PASSWORD=$(openssl rand -hex 32)
echo "::add-mask::$POSTGRES_PASSWORD"
export POSTGRES_PASSWORD

docker run --detach --rm --name schedule-postgres \
  --publish 127.0.0.1:5432:5432 \
  --env POSTGRES_DB=schedule_test \
  --env POSTGRES_PASSWORD postgres:16

# Ждём успешного подключения по TCP с тем же паролем, который получат тесты.
for attempt in {1..30}; do
  if PGPASSWORD="$POSTGRES_PASSWORD" psql -h 127.0.0.1 -U postgres -d schedule_test -w -c 'SELECT 1' > /dev/null 2>&1; then
    echo "password=$POSTGRES_PASSWORD" >> "$GITHUB_OUTPUT"
    exit 0
  fi
  sleep 2
done

echo "PostgreSQL не ответила за минуту" >&2
exit 1
