## Why
The AI must not run scripts in an authenticated session without the user knowing.

## What Changes
- Permission engine in Core (allow / ask / deny, per host override)
- Approval request over the pipe to the manager, toast with 60 s timeout
- Call log (JSON lines) with hashed scripts and URLs without query

## Impact
Specs: tool-permissions. New behaviour: execute_js asks by default.
