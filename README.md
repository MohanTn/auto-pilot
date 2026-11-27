# autopilot

A .NET CLI that takes an approved PRD spanning one or more repos on your machine and turns it into one GitLab MR per repo, each carrying verified evidence. Copilot CLI or pi acts as the orchestrator. It plans the work and delegates one sub-agent per repo. The CLI owns everything that must be trustworthy: freezing the PRD, running the checks, recording evidence and the audit trail, and opening the MRs.

`auto-pilot-simulation.html` shows the flow this implements.

## Install

```bash
dotnet pack src/AutoPilot.Cli -o ./nupkg
dotnet tool install -g AutoPilot.Cli --add-source ./nupkg
```

Requires `git`, `glab` (authenticated) and the harness (`copilot` or `pi`) on PATH. Works in WSL bash, Windows Terminal and PowerShell. The harness always runs in the terminal you started `autopilot run` from.

## Flow

```text
autopilot lint --prd PRDs/PRD-x.md      # also run in CI on the PRD MR
(PRD MR reviewed, approved, merged)      # the committed file is the frozen contract
autopilot run --prd PRDs/PRD-x.md        # harness starts in this terminal as orchestrator
  ├─ autopilot agent --repo api --task-file runs/.../tasks/api-1.md    (sub-agent per repo)
  ├─ autopilot verify        # until-loop gate: 0 pass, 1 fail -> fix tasks, 2 max rounds, 3 refused
  ├─ autopilot audit --event human.answer --msg "..."
  └─ autopilot mr --dry-run, then autopilot mr
```

`run` sets `AUTOPILOT_RUN` and `AUTOPILOT_HOME` for the session, so the orchestrator's calls don't need `--run`.

## PRD format

YAML front matter holds the machine-readable parts, and the markdown body holds context for humans and agents. See `PRDs/PRD-example.md`. Each condition names its `repo` and a `check` shell command. The command's exit code is the only thing that decides pass or fail. Repo paths may be absolute, `~/...`, or relative to the PRD file.

## Writing a PRD with the prd-author skill

`skills/prd-author/` contains a skill that interviews you, reads the target repos on your machine and writes `PRDs/PRD-<guid>.md` from `PRD-TEMPLATE.md`. The PRD includes file manifests, signatures, contracts and named tests, so smaller models can build from it. The skill runs `autopilot lint` until the PRD passes. Link it into your harness, then ask for "a PRD for ..." in a separate chat:

```bash
ln -s "$PWD/skills/prd-author" ~/.claude/skills/prd-author      # Claude Code
ln -s "$PWD/skills/prd-author" ~/.copilot/skills/prd-author     # Copilot CLI
ln -s "$PWD/skills/prd-author" ~/.pi/agent/skills/prd-author    # pi
```

## What is recorded

`runs/<prdId>/<runId>/`:

| Path | Content |
|---|---|
| `run.json` | PRD hash, branch, repos and their worktrees, current round, MR links |
| `ORCHESTRATOR.md` | Instructions the harness follows |
| `audit.jsonl` | Append-only, hash-chained events: run, session, agents, verify rounds, human answers, MRs. Check it with `autopilot audit --verify` |
| `agents/*.log` | Full prompt and transcript of every sub-agent |
| `rounds/<n>/evidence.json`, `<Cid>.log` | Per-condition exit code, duration, commit SHA, dirty flag, log sha256 |
| `tasks/` | Task files the orchestrator writes for sub-agents |

`mr` refuses unless the latest round is green, no worktree is dirty, every HEAD equals the verified commit, the PRD hash is unchanged and the audit chain is intact.

## Configuration

`autopilot.json` in the autopilot home (the folder `run` is started from, or the nearest parent that has the file). Environment variables override it:

| Variable | Default |
|---|---|
| `AUTOPILOT_HOME` | nearest folder with `autopilot.json`, else the current folder |
| `AUTOPILOT_HARNESS` | `copilot` (or `pi`) |
| `AUTOPILOT_HARNESS_PATH` | harness executable from PATH |
| `AUTOPILOT_WORKTREE_ROOT` | `~/.autopilot/worktrees` |
| `AUTOPILOT_SHELL` | `bash -c` on Linux, `powershell -NoProfile -Command` on Windows |

Harness argument templates (`interactive`, `headless`, with `{prompt}`) live in `autopilot.json`, so harness flags can change without a rebuild. Check that your Copilot admin policy allows the CLI.

## Develop

```bash
dotnet build
dotnet test
dotnet run --project src/AutoPilot.Cli -- lint --prd PRDs/PRD-example.md
```
