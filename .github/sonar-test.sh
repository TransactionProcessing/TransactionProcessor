#!/usr/bin/env bash
set -euo pipefail

if [ "$GITHUB_EVENT_NAME" = "pull_request" ] || [ "$GITHUB_EVENT_NAME" = "push" ]; then
  for project in \
    TransactionProcessor.BusinessLogic.Tests \
    TransactionProcessor.ProjectionEngine.Tests \
    TransactionProcessor.Aggregates.Tests \
    TransactionProcessor.Tests \
    TransactionProcessor.DatabaseTests; do
    results="$GITHUB_WORKSPACE/TestResults/$project"
    dotnet test "$project/$project.csproj" --configuration Release --no-build --results-directory "$results" -- \
      --coverlet --coverlet-output-format opencover --coverlet-file-prefix "$project" \
      --coverlet-exclude-by-attribute Obsolete
    if ! find "$results" -name '*opencover*.xml' -print -quit | grep -q .; then
      echo "OpenCover report missing for $project" >&2
      exit 1
    fi
  done
fi
