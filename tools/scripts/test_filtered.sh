#!/bin/bash
# Builds the solution, then runs the tests a filter picks in Core and Client side by side (a lane's check; the full run is test_all.sh).
#
#     tools/scripts/test_filtered.sh 'FullyQualifiedName~Dqk|FullyQualifiedName~Pod'
#
# Needs the GOLDBOX_*_DIR variables (tools/scripts/test_data.sh prints them), else real-data tests skip: look at the skipped count.
dotnet build GoldBox.sln -v q 2>&1 | grep -E " error |rror\(s\)" | sort -u | head -8
dotnet test tests/GoldBox.Core.Tests --no-build --filter "$1" 2>&1 | grep -E "^(Passed|Failed)!|^  Failed|error" > .c.log &
dotnet test tests/GoldBox.Client.Tests --no-build --filter "$1" 2>&1 | grep -E "^(Passed|Failed)!|^  Failed|error" > .k.log
wait; cat .c.log .k.log; rm -- .c.log .k.log
