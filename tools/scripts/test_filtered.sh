#!/bin/bash
# Builds the solution, then runs the tests a filter picks in Core and Client side by side (a lane's check; the full run is test_all.sh).
#
#     tools/scripts/test_filtered.sh 'FullyQualifiedName~Dqk|FullyQualifiedName~Pod'
#
# Needs the GOLDBOX_*_DIR variables (tools/scripts/test_data.sh prints them), else real-data tests skip: look at the skipped count.
# Exit 1 on a failed build, a failed test or an aborted run. When the test host crashes, dotnet still prints "Passed!" for the tests
# that ran before the crash; only its exit code and the "aborted" line tell (s254).
set -uo pipefail
if [[ $# -ne 1 || -z "$1" ]]; then
    echo "usage: $0 FILTER" >&2
    exit 2
fi
if ! log=$(dotnet build GoldBox.sln -v q 2>&1); then
    grep -E " error |rror\(s\)|Internal CLR error" <<< "$log" | sort -u | head -8
    echo "test_filtered: build FAILED"
    exit 1
fi

run() { # run NAME FILTER: the whole output, then the exit code on a line of its own
    dotnet test "tests/GoldBox.$1.Tests" --no-build --filter "$2" 2>&1
    echo "exit=$?"
}
status=0
report() { # report NAME OUTPUT
    local code=${2##*exit=}
    grep -E "^(Passed|Failed)!|^  Failed|error" <<< "$2"
    if grep -q "test run was aborted" <<< "$2"; then
        echo "$1: ABORTED, the test host crashed; tests after the crash did not run:"
        grep -A4 "test run was aborted" <<< "$2"
        status=1
    elif [[ "$code" != 0 ]]; then
        echo "$1: FAILED (dotnet test exit code $code)"
        status=1
    fi
}
exec {core}< <(run Core "$1")
exec {client}< <(run Client "$1")
report Core "$(cat <&"$core")"
report Client "$(cat <&"$client")"
exit "$status"
