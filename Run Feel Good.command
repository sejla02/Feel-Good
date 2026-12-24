#!/bin/bash
set -euo pipefail
cd -- "$(dirname -- "$0")"
export PATH="/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin"
# Also find Flutter next to the project folder and Docker's per-user command line tools.
export PATH="$PATH:$PWD/../../flutter/bin:$HOME/.docker/bin"
umask 077

pause_on_error() {
    local code=$?
    if (( code != 0 )); then
        echo
        read -r -p 'Press Enter to close this window. ' || true
    fi
}
trap pause_on_error EXIT

mode=${1:-desktop}
case "$mode" in desktop|api|android) ;; *) echo 'Usage: Run Feel Good.command [desktop|api|android]'; exit 2;; esac

if [[ ! -e .env ]]; then
    database_password=$(/usr/bin/openssl rand -hex 24)
    signing_key=$(/usr/bin/openssl rand -hex 32)
    queue_password=$(/usr/bin/openssl rand -hex 24)
    (
        set -o noclobber
        printf '%s\n' "POSTGRES_PASSWORD=$database_password" "JWT_KEY=$signing_key" "RABBITMQ_PASSWORD=$queue_password" \
            'DEMO_ADMIN_PASSWORD=FeelGood-Admin-210211!' \
            'DEMO_MEMBER_PASSWORD=FeelGood-Member-210211!' \
            'DEMO_TRAINER_PASSWORD=FeelGood-Trainer-210211!' 'DEMO_DATA=true' > .env
    )
fi

if ! command -v docker >/dev/null || ! docker compose version >/dev/null 2>&1; then
    echo 'Install Docker Desktop with Docker Compose, then double-click again.'
    exit 1
fi

if ! docker info --format '{{.ServerVersion}}' >/dev/null 2>&1; then
    echo 'Starting Docker Desktop…'
    if ! open -a Docker; then
        echo 'macOS could not launch Docker Desktop. Open or reinstall Docker Desktop, then retry.'
        exit 1
    fi
    for ((i=0; i<30; i++)); do
        if docker info --format '{{.ServerVersion}}' >/dev/null 2>&1; then break; fi
        sleep 2
    done
    if ! docker info --format '{{.ServerVersion}}' >/dev/null 2>&1; then
        echo 'Docker is still unavailable. Finish Docker Desktop setup and retry.'
        exit 1
    fi
fi

docker compose up -d --build
echo 'Waiting for the Feel Good API…'
ready=false
for ((i=0; i<40; i++)); do
    if curl --silent --fail --max-time 2 http://127.0.0.1:5080/health >/dev/null; then
        ready=true
        break
    fi
    sleep 2
done
if [[ "$ready" != true ]]; then
    docker compose logs --tail 35 api database
    echo 'The Feel Good API did not become ready.'
    exit 1
fi

echo 'Feel Good API is ready at http://127.0.0.1:5080.'
echo 'Desktop username: admin. Android username: member.'
echo 'Emails arrive in the test mailbox at http://127.0.0.1:8025 unless SMTP is set in .env.'
echo 'Use the corresponding demo passwords in the local .env.'
case "$mode" in
    api) exit 0;;
    desktop)
        cd desktop/feel_good_desktop
        flutter run -d macos --dart-define=API_BASE_URL=http://127.0.0.1:5080
        ;;
    android)
        # Start an Android emulator first. Flutter selects the attached Android target.
        cd mobile/feel_good_mobile
        flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5080
        ;;
esac
