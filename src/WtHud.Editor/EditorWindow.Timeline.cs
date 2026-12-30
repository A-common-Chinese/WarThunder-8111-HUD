// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using System.Windows;
using WtHud.Customization;

namespace WtHud.UI.EditorWpf;

public sealed partial class EditorWindow
{
    /// <summary>Refresh the real editor preview at a timeline playhead time (passed to WtHud.exe as WT_PREVIEW_ANIM_TIME).</summary>
    internal void SetTimelinePreviewTime(double? seconds)
    {
        _previewAnimationTime = seconds;
        RefreshPreview(useUnsaved: _dirty);
    }

    private void OpenModuleAnimationTimeline(HudModuleDef module)
    {
        WorkspaceTabs.SelectedIndex = 0; // HUD 预览 must be the visible tab for live refresh
        var dialog = new AnimationTimelineWindow(this, "模块 · " + ModuleName(module.Id),
            () => module.Animation,
            spec => { module.Animation = spec; MarkDirty(); })
        {
            Owner = this,
        };
        dialog.ShowDialog();
        CloseTimelinePreview();
        // Refresh the Inspector so the old (retained) animation fields reflect the new clip state.
        BuildTree();
        SelectModule(module.Id);
    }

    private void OpenElementAnimationTimeline(HudElementDef element)
    {
        WorkspaceTabs.SelectedIndex = 0;
        var dialog = new AnimationTimelineWindow(this, "元素 · " + element.Id,
            () => element.Animation,
            spec => { element.Animation = spec; MarkDirty(); })
        {
            Owner = this,
        };
        dialog.ShowDialog();
        CloseTimelinePreview();
        if (FindCustomParent(element) is { } parent)
        {
            BuildTree();
            SelectModule(parent.Id);
        }
    }

    private void CloseTimelinePreview()
    {
        _previewAnimationTime = null;
        RefreshPreview(useUnsaved: _dirty);
    }
}
