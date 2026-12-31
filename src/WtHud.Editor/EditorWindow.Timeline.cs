// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    private const double PreviewDefaultWidth = 760;
    private const double PreviewDefaultHeight = 427;
    private const double ProblemsDefaultHeight = 86;

    private AnimationTimelinePanel? _activeTimeline;
    private string? _timelineReturnModuleId;
    private bool _closingTimeline;

    /// <summary>Data directory of the opened project (for expression editor variable/user-var lookup).</summary>
    internal string ProjectDataDirectory => _set.BaseDirectory;

    /// <summary>Refresh the real editor preview at a timeline playhead time (passed to WtHud.exe as WT_PREVIEW_ANIM_TIME).</summary>
    internal void SetTimelinePreviewTime(double? seconds)
    {
        _previewAnimationTime = seconds;
        if (_activeTimeline is null) return;
        RequestTimelinePreviewAsync();
    }

    /// <summary>Select which animation state the timeline preview should show ("@default" or state id).</summary>
    internal void SetTimelinePreviewState(string? stateKey)
    {
        _previewAnimationState = stateKey;
        if (_activeTimeline is null) return;
        RequestTimelinePreviewAsync();
    }

    /// <summary>Preview-only variable overrides for timeline (name=value;...); null clears.</summary>
    internal void SetTimelinePreviewVariables(string? overrides)
    {
        _previewVariableOverrides = string.IsNullOrWhiteSpace(overrides) ? null : overrides;
        if (_activeTimeline is null) return;
        RequestTimelinePreviewAsync();
    }

    private void OpenModuleAnimationTimeline(HudModuleDef module)
    {
        if (_activeTimeline is not null) CloseActiveTimeline(restoreSelection: true);
        WorkspaceTabs.SelectedIndex = 0; // timeline dock lives inside the HUD 预览 tab
        _timelineReturnModuleId = module.Id;
        var panel = new AnimationTimelinePanel(this, "模块 · " + ModuleName(module.Id),
            () => module.Animation,
            spec => { module.Animation = spec; MarkDirty(); },
            () => CloseActiveTimeline(restoreSelection: true));
        ShowTimeline(panel);
    }

    private void OpenElementAnimationTimeline(HudElementDef element)
    {
        if (_activeTimeline is not null) CloseActiveTimeline(restoreSelection: true);
        WorkspaceTabs.SelectedIndex = 0;
        var parent = FindCustomParent(element);
        _timelineReturnModuleId = parent?.Id;
        var panel = new AnimationTimelinePanel(this, "元素 · " + element.Id,
            () => element.Animation,
            spec => { element.Animation = spec; MarkDirty(); },
            () => CloseActiveTimeline(restoreSelection: true));
        ShowTimeline(panel);
    }

    private void ShowTimeline(AnimationTimelinePanel panel)
    {
        _previewVariableOverrides = null;
        _activeTimeline = panel;
        TimelineHost.Content = panel;
        TimelineDock.Visibility = Visibility.Visible;
        if (ProblemsRow is not null) ProblemsRow.Height = new GridLength(0);
        // Let the preview auto-fit the remaining height so the whole HUD (including the bottom
        // gauges) stays visible above the docked timeline instead of being clipped.
        PreviewImage.Width = double.NaN;
        PreviewImage.Height = double.NaN;
        PreviewImage.HorizontalAlignment = HorizontalAlignment.Stretch;
        PreviewImage.VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>Dismiss the timeline dock. restoreSelection=false when the user is already navigating elsewhere.</summary>
    private void CloseActiveTimeline(bool restoreSelection = true)
    {
        if (_closingTimeline || _activeTimeline is null) return;
        _closingTimeline = true;
        try
        {
            _activeTimeline.Shutdown();
            TimelineHost.Content = null;
            TimelineDock.Visibility = Visibility.Collapsed;
            _activeTimeline = null;
            if (ProblemsRow is not null) ProblemsRow.Height = new GridLength(ProblemsDefaultHeight);
            PreviewImage.Width = PreviewDefaultWidth;
            PreviewImage.Height = PreviewDefaultHeight;
            _previewAnimationTime = null;
            _previewAnimationState = null;
            _previewVariableOverrides = null;
            RefreshPreview(useUnsaved: _dirty);
            var moduleId = _timelineReturnModuleId;
            _timelineReturnModuleId = null;
            if (restoreSelection && !string.IsNullOrEmpty(moduleId) && _set.Layout.Modules.ContainsKey(moduleId))
            {
                BuildTree();
                SelectModule(moduleId);
            }
        }
        finally { _closingTimeline = false; }
    }

    /// <summary>Called from OnTreeSelected: selecting another node ends the docked timeline without re-selecting the old module.</summary>
    private void DismissTimelineForNavigation()
    {
        if (_activeTimeline is not null && !_closingTimeline) CloseActiveTimeline(restoreSelection: false);
    }
}
