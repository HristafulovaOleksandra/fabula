$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)
$tests = (Resolve-Path "ml-service/tests").Path
docker compose run --rm --no-deps -v "${tests}:/service/tests:ro" ml-service sh -c "pip install -q --root-user-action=ignore -r tests/requirements.txt && python -m pytest -q -p no:cacheprovider tests"
exit $LASTEXITCODE
