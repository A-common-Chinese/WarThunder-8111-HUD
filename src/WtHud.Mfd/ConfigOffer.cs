// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

using WtHud.Hud;

namespace WtHud.Telemetry;

public sealed class ConfigOffer
{
    public string Address { get; init; } = "";
    public string NodeId { get; init; } = "";
    public string Name { get; init; } = "";
    public string Type { get; init; } = "";
    public FormationProfile Profile { get; init; }

    /// <summary>发送方带的机场锚点；空 = 没带，无法校验队标。</summary>
    public bool HasAnchor { get; init; }
    public double AnchorXn { get; init; }
    public double AnchorYn { get; init; }
    public bool AnchorFriendly { get; init; }

    /// <summary>队标与本机一致（true）。false 可能是「没带锚点」或「刚进图还没有机场表」。</summary>
    public bool TeamVerified { get; init; }

    public DateTime AtUtc { get; init; } = DateTime.UtcNow;
    public double AgeS => Math.Max(0, (DateTime.UtcNow - AtUtc).TotalSeconds);

    /// <summary>列表里的称呼：有昵称用昵称，没有就用 IP。</summary>
    public string Label => string.IsNullOrWhiteSpace(Name) ? Address : Name;
}
