# WinUI construction recipe

Open index.html as an offline gallery. Each PNG has a same-name Markdown build sheet and a linked task. These images are layout targets drawn from fictional data. Do not embed mockup images into production views. The large navy title bar, footer, shadows and sample text illustrate hierarchy. Use the host chrome, existing title bar and theme resources. Dialog illustrations isolate the content. Use the owning XamlRoot and a real ContentDialog or the specified inline panel.

## 1  Locate ownership

Read the project XAML, backing class, view model, commands and DI registrations before adding a type. Existing windows are Window_WorkflowScreenshots_Initialize and Window_WorkflowScreenshots_Review. Management is a proposed library-owned Window. Settings stays embedded. The recording transport replaces the camera content in the host button. Review and capture failure panels reuse the original windows. The map page owns its details, directions and check-in states. The editor is a proposed page. Do not create one native window per PNG.

## 2  Compose and bind

1. Follow the actual constitution. Use file-scoped namespaces, constructor injection and the existing Add... registration. Register internal screenshot windows before activation and detach on close. Keep core DTOs separate from UI types.
2. Use an Auto header, star content and Auto command row. Start with 16 epx outer padding, 12 between groups, 8 between related controls and 4 inside dense sections. Use Auto rows and wrapping rather than fixed text heights. Put scrolling around the content so the footer remains accessible. Use virtualized ListView for long collections.
3. Use the existing card, text, warning, accent and critical theme resources. Honor high contrast. Map icons and state text accompany color. The illustrated palette is a visual reference only.
4. Use x:Bind with explicit Mode=OneWay for changing status and Mode=TwoWay for editable drafts. Use CommunityToolkit ObservableProperty and RelayCommand. Recalculate CanExecute on IsBusy, selection, mode, active session and validation changes. Code-behind handles only window, focus and view plumbing. In typed templates set x:DataType. Keep DPI conversion in the capture and map adapters.
5. Start with the existing 960 effective-pixel map transition. For new windows choose a breakpoint from measured minimum content widths. Use VisualStateManager and AdaptiveTrigger to stack inspector below content. Do not hard-code a screen resolution or force horizontal scrolling.
6. Give interactive controls stable AutomationProperties.AutomationId and readable Name. Retain existing identifiers. Suggested prefixes are Workflow.Manager, Workflow.Video, Workflow.Steps and Wayfinding.Editor. Set status updates to Polite. Do not announce per-frame progress. Cancel returns to the initiating control. Do not let destructive actions default to Enter.
7. Recheck current command availability inside the service to protect against stale menus. Marshal UI updates to the owning dispatcher, unsubscribe on unload and cancel stale work. Never allow an earlier session to update a later one.

## 3  Adapt the starting pattern

This is a structure example. Bind to real members in the owning project. It is not a drop-in page.

```xml
<Grid Padding="16" RowSpacing="12">
  <Grid.RowDefinitions>
    <RowDefinition Height="Auto"/>
    <RowDefinition Height="*"/>
    <RowDefinition Height="Auto"/>
  </Grid.RowDefinitions>
  <InfoBar IsOpen="{x:Bind ViewModel.HasError, Mode=OneWay}"
           Message="{x:Bind ViewModel.ErrorMessage, Mode=OneWay}"
           Severity="Error" IsClosable="False"/>
  <ListView Grid.Row="1" ItemsSource="{x:Bind ViewModel.Workflows, Mode=OneWay}"
            SelectedItem="{x:Bind ViewModel.SelectedWorkflow, Mode=TwoWay}"
            AutomationProperties.AutomationId="Workflow.Manager.List"
            AutomationProperties.Name="Existing workflows"/>
  <Button Grid.Row="2" Content="Save changes" HorizontalAlignment="Right"
          Command="{x:Bind ViewModel.SaveCommand}"
          AutomationProperties.AutomationId="Workflow.Manager.Save"/>
</Grid>
```

## 4  Compare and fix

Test synthetic content at 100/125/150/200% display scale and 200% text. Check narrow width, maximum size, keyboard only, Narrator, light, dark and high contrast. Inspect empty, busy, success, validation, cancellation and file failures. Compare hierarchy, visibility and focus against each PNG. Record view ID, changed files, environment, observed differences, fixes and rerun in the feature report. The library deliberately excludes its own windows from capture. Use an independent authorized local test harness or manual inspection. Never weaken those exclusions to gather evidence.
