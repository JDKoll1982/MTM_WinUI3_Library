# MTM Screenshot Toolkit 1.0.0

Extract first. Open index.html for the offline gallery. Read Review.md for the integration trace, current risks and implementation checklist. Design contains three proposed windows and three SVG diagrams with editable Graphviz sources.

## Install only the relevant subtree

1. In MTM_Receiving_Application on Module_Receiving-MultiFix-Branch merge the contents of Receiving/ into the repository root. Include hidden files. The existing tracked folder is .github/Skills with a capital S. Keep its spelling. Preserve both .mtm-managed.json files. Inspect any existing skill with the same name before copying.
2. In MTM_WinUI3_Library merge the contents of Library/ into its root. The publisher lives in .github/skills/mtm-screenshot-publish. Its payload is the source for both portable skills. Keep it together. New consumers receive only that payload. The Receiving companion stays in Receiving.
3. Use Python 3.10+ and Git for package checks. The actual renderer requires the library checkout and .NET 10 x64. Review each diff. No repository edits or remote releases are performed by extracting this kit.

## Prompts for the agents

**Receiving** — Use mtm-receiving-screenshots and mtm-screenshot-annotate. Review the current docs/Tutorial Screenshots manifests and raw images. Reproduce the examples in separate temporary folders. Annotate the requested workflow using its visible controls and verified outcomes. Preserve the existing spec and screenshots until reviewed. Run mtm-screenshot-review and report omissions, redactions and evidence of validation.

**Library** — Use mtm-screenshot-publish. Compare the payload against the current renderer and CLI. Update the shared annotation and review skills and test them. Prepare a dry run for each explicitly selected consumer and show base revisions, conflicts and changes. Push only to authorized review branches. Never distribute Receiving examples to other hosts.

## Package checks

From the extracted root run the following commands. The second test writes only to a temporary local Git remote.

```powershell
python -B Receiving/.github/Skills/mtm-screenshot-annotate/scripts/test_check.py
python -B Library/.github/skills/mtm-screenshot-publish/scripts/test_publish.py
```

The companion skill contains the exact sample commands. For each staged render run the review script with workflow, spec and staging paths. These examples are focused excerpts. Do not replace a complete tutorial with a sample. The gallery is for internal review.
