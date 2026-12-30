# SpecKit Setup

Record of the Spec Kit and SpecKit Companion installation in this repository: every component
installed, the source URL it came from, and what it is for.

## CLI and Core Scaffolding

| Component | Version | Source URL | Purpose |
| --- | --- | --- | --- |
| `specify` CLI (`specify-cli`) | 1.4.3 | <https://github.com/github/spec-kit> | Command-line tool that scaffolds Spec Kit and manages integrations, extensions, presets and workflows. Installed as a `uv` tool. |
| Copilot integration (agents, prompts, hooks) | 1.4.3 (bundled) | Bundled with the CLI (`specify init --here --force --non-interactive --integration copilot --integration-options="--commands" --script ps`) | 71 command agents in `.github/agents`, 71 prompt selectors in `.github/prompts`, and runtime hooks in `.github/hooks/speckit.json` wired to `.specify/events.py`. |
| Shared scripts and templates | 1.4.3 (bundled) | Bundled with the CLI | PowerShell scripts under `.specify/scripts/powershell` and templates under `.specify/templates` (spec, plan, tasks, checklist, constitution). |
| Core workflow `speckit` | 1.0.2 (bundled) | Bundled with the CLI | Runs specify → plan → tasks → implement with review gates. |

## Official Extensions

Installed from the default catalog at <https://raw.githubusercontent.com/github/spec-kit/main/extensions/catalog.json>
(entries point to <https://github.com/github/spec-kit>).

| Extension | Version | Source URL | Purpose |
| --- | --- | --- | --- |
| `assess` | 1.0.2 | <https://github.com/github/spec-kit> | Idea assessment pipeline (intake, research, define, shape, decide) before `/speckit.specify`. |
| `bug` | 1.0.2 | <https://github.com/github/spec-kit> | Bug triage workflow: assess, fix and test a bug report with reports under `.specify/bugs/<slug>/`. |
| `git` | 1.0.8 | <https://github.com/github/spec-kit> | Feature branch creation, numbering and validation, plus optional per-step commit hooks. |
| `github` | 1.0.6 | <https://github.com/github/spec-kit> | Converts a feature's task list into dependency-ordered GitHub issues (`speckit.github.taskstoissues`). |
| `agent-context` | 1.0.3 | <https://github.com/github/spec-kit> | Keeps the managed Spec Kit section in `.github/copilot-instructions.md` in sync with the current plan. |

## SpecKit Companion

| Component | Version | Source URL | Purpose |
| --- | --- | --- | --- |
| `companion` extension | 0.27.0 | <https://github.com/alfredoperez/speckit-companion/releases/download/speckit-ext-v0.27.0/companion-0.27.0.zip> | Records each spec-kit run into `.spec-context.json` for the VS Code sidebar and canvas: status, resume, auto, classify, implement, doctor and 10 step hooks. |
| Workflow `speckit-companion` | 1.0.0 | Registered from `.specify/extensions/companion/workflows/speckit-companion.workflow.yml` | Companion SDD pipeline: specify → route by size → plan → tasks → implement → converge. |

## Community Extensions

Resolved from the community catalog at <https://raw.githubusercontent.com/github/spec-kit/main/extensions/catalog.community.json>
and installed from each project's pinned release archive.

| Extension | Version | Source URL | Purpose |
| --- | --- | --- | --- |
| `verify` | 1.0.3 | <https://github.com/ismaelJimenez/spec-kit-verify/archive/refs/tags/v1.0.3.zip> | Read-only post-implementation gate that checks the code against spec, plan, tasks and constitution and writes a verification report. |
| `verify-tasks` | 1.2.0 | <https://github.com/datastone-inc/spec-kit-verify-tasks/archive/refs/tags/v1.2.0.zip> | Detects phantom completions: tasks marked `[X]` that were never actually implemented. |
| `review` | 1.0.1 | <https://github.com/ismaelJimenez/spec-kit-review/archive/refs/tags/v1.0.1.zip> | Multi-agent code review (code, comments, tests, errors, types, simplify) over the changed files. |
| `security-review` | 2.0.0 | <https://github.com/DyanGalih/security-review/archive/refs/tags/v2.0.0.zip> | Secure-by-design security audits of the project, staged changes, branches/PRs, plans and tasks. |
| `tdd` | 1.1.2 | <https://github.com/d0whc3r/spec-kit-tdd/releases/download/v1.1.2/tdd-1.1.2.zip> | Red-green-refactor loop during implementation with a per-feature test list and recorded evidence. |
| `cleanup` | 1.0.0 | <https://github.com/dsrednicki/spec-kit-cleanup/archive/refs/tags/v1.0.0.zip> | Post-implementation quality gate: fixes small issues, creates tasks for medium ones, reports large ones. |
| `doctor` | 1.0.0 | <https://github.com/KhawarHabibKhan/spec-kit-doctor/archive/refs/tags/v1.0.0.zip> | Read-only health check of the Spec Kit install: structure, agents, features, scripts, extensions, git. |

## Presets

| Preset | Version | Source URL | Purpose |
| --- | --- | --- | --- |
| `constitution-sync` | 1.0.0 | Bundled default catalog: <https://raw.githubusercontent.com/github/spec-kit/main/presets/catalog.json> | Restores guarded constitution seeding and `/constitution` propagation for materialized templates. |
| `vscode-ask-questions` | 1.0.0 | <https://github.com/fdcastel/spec-kit-presets/releases/download/vscode-ask-questions-v1.0.0/vscode-ask-questions.zip> | Batches `/speckit.clarify` questions through VS Code's native question picker. |
| `spec-review-layout` | 0.6.1 | <https://github.com/ryukirin/spec-kit-preset-review-layout/archive/refs/tags/v0.6.1.zip> | Lays out `spec.md` for review with Mermaid overview maps, scenario tables and labeled sub-rules. |
| `explicit-task-dependencies` | 1.0.0 | <https://github.com/Quratulain-bilal/spec-kit-preset-explicit-task-dependencies/archive/refs/tags/v1.0.0.zip> | Adds `(depends on T###)` declarations and an execution-wave DAG to `tasks.md`. |
| `toc-navigation` | 1.0.0 | <https://github.com/Quratulain-bilal/spec-kit-preset-toc-navigation/archive/refs/tags/v1.0.0.zip> | Adds a navigable table of contents to generated `spec.md`, `plan.md` and `tasks.md`. |

## Repository-Authored Files

| File | Purpose |
| --- | --- |
| `.specify/memory/constitution.md` | Project constitution (v1.0.0) grounded in the library's architecture and rules. |
| `.vscode/settings.json` | Sets `speckit.aiProvider=copilot`, `speckit.specDirectories=["specs"]`, `speckit.defaultWorkflow=speckit-companion` and the default solution. |
| `tools/spec-kit/verify-setup.ps1` | Read-only check of the whole setup; exits non-zero on drift. |
| `tools/spec-kit/sync-command-skills.ps1` | Regenerates the `/speckit-*` skill wrappers under `.github/skills` from the installed commands. |
| `.github/skills/speckit-*/SKILL.md` | 71 generated entry-point wrappers, one per installed command. |

## Install Notes

- `verify` and `review` were installed from locally adjusted copies of their pinned archives because
  their published manifests name scripts with a file extension (`load-config.sh`,
  `detect-changed-files.sh`), which `specify` 1.4.3 rejects. Only the script artifact names changed
  (`-bash` / `-pwsh`); file paths and behaviour are unchanged. Upstream issues:
  <https://github.com/ismaelJimenez/spec-kit-verify/issues/3> and
  <https://github.com/ismaelJimenez/spec-kit-review/issues/6>.
- `specify self check` reports an update available (1.4.3 → 1.5.1); the CLI was left at 1.4.3.

## See Also

- [README.md](README.md)
- [.specify/memory/constitution.md](.specify/memory/constitution.md)
- [tools/spec-kit/verify-setup.ps1](tools/spec-kit/verify-setup.ps1)
