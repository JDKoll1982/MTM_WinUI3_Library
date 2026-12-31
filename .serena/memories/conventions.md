# Conventions — MTM_WinUI3_Library

- Prefixes: `Service_`, `IService_`, `ViewModel_`, `View_`, `Window_`, `Helper_`, `Model_`, `Enum_`. Async methods end with `Async`; namespaces are file-scoped and match folders; tests are named after the type they pin.
- `Directory.Build.props`: `LangVersion=latest`, `Nullable=enable`, `ImplicitUsings=enable`, `Platforms=x64`, `EnableNETAnalyzers=true`, `AnalysisLevel=latest`, `EnforceCodeStyleInBuild=true`; `TreatWarningsAsErrors` stays false until a burn-down says otherwise.
- `.editorconfig` is style source of truth: 4-space C#/XAML, 2-space project/JSON/XML, Allman braces, existing switch-block indentation, file-scoped namespaces.
- Core projects target `net10.0` and must not reference WinUI/Windows App SDK; WinUI projects target `net10.0-windows10.0.22621.0`. Use constructor injection and one `Add...` DI extension (`AddWorkflowScreenshots`, `AddFactoryWayfinding`).
- Views use `x:Bind` only; ViewModels use `[ObservableProperty]`/`[RelayCommand]`; no business logic in code-behind.
- Tests: focused xUnit per behavior; Screenshots uses FluentAssertions, Wayfinding uses xUnit `Assert`; never use production captures as fixtures.
- Privacy/offline: no network/tile layers/employee/site data; synthetic fixtures only. Schema versions round-trip; raw captures immutable; back up before overwrite, stage/validate before promote, journal recovery idempotent.
- Guardrails: never commit secrets or real data; ask John before deleting, committing or pushing; local CI only (no hosted workflows/GitHub Actions).