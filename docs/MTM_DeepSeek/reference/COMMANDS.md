# Spec Kit installation index

Reviewed [SpecKit_Setup.md](https://github.com/JDKoll1982/MTM_WinUI3_Library/blob/5284b5400dbcec44cf884892ec2b8786ee971b6d/SpecKit_Setup.md), the Copilot integration manifest and extension registry. The 76 names below are the registered command inventory at that revision. The live installation check remains mandatory. See the root setup document for release pins and installer notes.

|Group|Registered commands|Selectors|
|---|---:|---|
|bug|3|`/speckit.bug.assess` · `/speckit.bug.fix` · `/speckit.bug.test`|
|agent-context|1|`/speckit.agent-context.update`|
|verify-tasks|2|`/speckit.verify-tasks.run` · `/speckit.verify-tasks`|
|security-review|10|`/speckit.security-review.audit` · `/speckit.security-review.staged` · `/speckit.security-review.branch` · `/speckit.security-review.plan` · `/speckit.security-review.tasks` · `/speckit.security-review.followup` · `/speckit.security-review.apply` · `/speckit.security-review.export` · `/speckit.security-review.verify` · `/speckit.security-review.init`|
|cleanup|2|`/speckit.cleanup.run` · `/speckit.cleanup`|
|doctor|2|`/speckit.doctor.check` · `/speckit.doctor`|
|verify|1|`/speckit.verify.run`|
|review|7|`/speckit.review.run` · `/speckit.review.code` · `/speckit.review.comments` · `/speckit.review.tests` · `/speckit.review.errors` · `/speckit.review.types` · `/speckit.review.simplify`|
|companion|24|`/speckit.companion.before-step` · `/speckit.companion.after-step` · `/speckit.companion.after-specify` · `/speckit.companion.after-plan` · `/speckit.companion.after-tasks` · `/speckit.companion.after-implement` · `/speckit.companion.before-converge` · `/speckit.companion.after-converge` · `/speckit.companion.before-bug` · `/speckit.companion.after-bug` · `/speckit.companion.status` · `/speckit.companion.resume` · `/speckit.companion.amend` · `/speckit.companion.project` · `/speckit.companion.specify` · `/speckit.companion.plan` · `/speckit.companion.tasks` · `/speckit.companion.implement` · `/speckit.companion.classify` · `/speckit.companion.mark-complete` · `/speckit.companion.auto` · `/speckit.companion.doctor` · `/speckit.companion.on-prompt` · `/speckit.companion.on-stop`|
|tdd|4|`/speckit.tdd.setup` · `/speckit.tdd.plan` · `/speckit.tdd.run` · `/speckit.tdd.verify`|
|assess|5|`/speckit.assess.intake` · `/speckit.assess.research` · `/speckit.assess.define` · `/speckit.assess.shape` · `/speckit.assess.decide`|
|git|5|`/speckit.git.feature` · `/speckit.git.validate` · `/speckit.git.remote` · `/speckit.git.initialize` · `/speckit.git.commit`|
|github|1|`/speckit.github.taskstoissues`|
|core|9|`/speckit.analyze` · `/speckit.clarify` · `/speckit.constitution` · `/speckit.implement` · `/speckit.converge` · `/speckit.plan` · `/speckit.checklist` · `/speckit.specify` · `/speckit.tasks`|

Resolve an agent as .github/agents/<command>.agent.md and its prompt selector under .github/prompts. The generated skill form replaces dots with hyphens under .github/skills. For example /speckit.companion.plan corresponds to speckit-companion-plan. Leave generated wrappers, .specify events and registries untouched. Internal before/after/on hooks are listed for identification. They are not extra implementation steps.

- CLI and Copilot integration 1.5.1. Default Companion extension 0.45.0 and workflow 1.1.0. Core workflow 1.0.2 remains available.
- Presets cover constitution sync, VS Code question picker, review layout, explicit task dependencies and generated tables of contents. Keep their output in the real Spec Kit files.
- The setup file records locally adjusted review and verify manifests. Do not reinstall or blanket-upgrade tooling. The current provider remains Copilot. Select the available DeepSeek model in the host interface. A registered command is not proof that a separate DeepSeek client can dispatch it.

