#!/usr/bin/env bash
# PreToolUse hook for Bash: refuses `dotnet user-secrets list` unless its output is cut down to names (CLAUDE.md, #90).
# Claude Code sends the tool call as JSON on stdin; exit 2 refuses it and shows stderr to the session.
set -euo pipefail

input=$(cat)
# Without jq, or on input it can't read, check the raw JSON: refusing too much beats printing a secret.
command_line=$(jq -er '.tool_input.command' <<<"$input" 2>/dev/null) || command_line=$input
command_line=${command_line//$'\\\n'/ }

# Remove every names-only listing; any listing still there would print values.
names_only="dotnet +user-secrets +list( +(--project|-p|--id) +[^[:space:]|;&<>()\`]+)*( +2>(&1|/dev/null))? *\| *sed -n 's/ = \.\*//p'"
while [[ $command_line =~ $names_only ]]; do
	command_line=${command_line/"${BASH_REMATCH[0]}"/ }
done

listing=$'dotnet +user-secrets([ \t]+[^ \t\n|;&]+)*[ \t]+list([^[:alnum:]_-]|$)'
if [[ $command_line =~ $listing ]]; then
	echo "Blocked: this would print secret values (CLAUDE.md). List names only:" >&2
	echo "  dotnet user-secrets list --project src/UI | sed -n 's/ = .*//p'" >&2
	exit 2
fi
