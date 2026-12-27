// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Globalization;
using WtHud.Customization;
using WtHud.Telemetry;

using WtHud.UI;

namespace WtHud.Hud;

/// <summary>一架友机的**相对**方位（已减去本机航向）与距离。几何层不需要知道航向，无罗盘机型也能用。</summary>
public readonly record struct FriendlyContact(double RelBearingDeg, double RangeM, string Icon);

/// <summary>引导动作。只表达"该加速、该减速、还是已经稳住"，具体文字由几何层按语言输出。</summary>
public enum FormationAction
{
    None,
    Accelerate,
    Decelerate,
    Hold,
}

/// <summary>
/// 针对最近一架友机的直接引导：往哪边转多少度、现在多远、目标多远、油门怎么动。
/// <para>TurnDeg 就是相对方位（+ = 友机在右侧 = 右转）。</para>
/// <para>DeltaKmh 是"油门大概要动多少"：正 = 需要加速，负 = 需要减速，单位 km/h。
/// 由接近率与期望接近率之差反推，是按 TAS 估的近似值（HUD 显示 IAS，高速时两者有差）。</para>
/// <para>高度差不在这里 —— map_obj 没有 z，单机拿不到友机高度。</para>
/// </summary>
public readonly record struct FormationLead(
    double TurnDeg, double RangeM, double TargetRangeM, FormationAction Action, double DeltaKmh,
    // 长机转向率（°/s，正 = 右转）与来源。0 = 没有提前量，界面不显示这一行。
    double LeadRateDeg = 0, bool LeadFromLink = false,
    // 长机转弯的横向过载（G）与是否超过告警阈值；超了就把上面那行换成「转弯过急」
    double TurnG = 0, bool OverG = false,
    // 本机真空速（km/h）。速度条要画「我在哪、该到哪」两个标记，只有 DeltaKmh 是画不出来的。
    // 0 = 未知，此时不画速度条（地面静止也走这条路，没有编队意义）。
    double CurrentKmh = 0);

/// <summary>长机转向辅助的指令：坡压多了 / 压少了 / 正好。</summary>
public enum TurnAssistAction { BankMore, BankLess, Hold }

/// <summary>
/// 垂直引导。正 <paramref name="ErrorM"/> = 本机比该在的位置低，需要爬。
/// <para><paramref name="Priority"/> 在「编队未完成且高度差超门槛」时为真：
/// 这条会提到速度条下面、加大字号，同时油门建议让位（先爬到位再修速度）。</para>
/// <para><paramref name="FarRangeM"/> 非空 = 爬升阶段被甩得太远，破例多画一行距离
/// （只画距离，横向引导仍然等高度到位）。<paramref name="FarTargetM"/> 是那行右半边的目标距离。</para>
/// </summary>
public readonly record struct VerticalCue(double ErrorM, double RateMs, bool Stale, bool Priority, bool AtTarget,
                                          double? FarRangeM = null, double? FarTargetM = null);

/// <summary>
/// 长机转向辅助的显示数据。
/// <para>横带两端固定 ±60°，绿标是当前坡度、琥珀标是目标坡度 ——
/// 和僚机那套「圈=该飞的方向」不同，长机这边两个标都是**坡度**，所以要放在单独的带上，
/// 不能挂在航向带上（同一符号两套语义会误读）。</para>
/// </summary>
public readonly record struct TurnAssistCue(
    int Dir, double BankNowDeg, double TargetBankDeg, double TargetRateDeg,
    double TargetG, TurnAssistAction Action, bool Arming);

/// <summary>
/// 编队引导两条条的刻度换算。
/// <para>抽成纯函数是为了能断言映射本身（满偏、归零、越界钳位），不必渲染出图。</para>
/// </summary>
public static class FormationBarScale
{
    /// <summary>
    /// 速度条半量程（km/h）：轴心是目标速度，左右各 120。
    /// <para>和建议量的上限（114 km/h）对齐 —— 原来给 200，点最多只能走到 57% 的位置，
    /// 远看永远像"偏了一点点"，反而读不出力度。</para>
    /// </summary>
    public const double SpeedHalfKmh = 120;

    /// <summary>加速度条半量程（km/h）：轴心是「不用改」，左右各 120。</summary>
    public const double AccelHalfKmh = 120;

    /// <summary>
    /// 速度条位置（-1..1）：正 = 比目标快（块在轴心右侧），负 = 比目标慢。
    /// <para>用「目标速度」当轴心而不是本机速度：目标是飞行员要落到的地方，把它钉在中心，
    /// 块往哪边偏就是往哪边修，位置本身就成了「差多少」的读数。</para>
    /// </summary>
    public static double SpeedFrac(double currentKmh, double targetKmh)
        => Math.Clamp((currentKmh - targetKmh) / SpeedHalfKmh, -1.0, 1.0);

    /// <summary>加速度条位置（-1..1）：正 = 该加速，负 = 该减速。</summary>
    public static double AccelFrac(double deltaKmh)
        => Math.Clamp(deltaKmh / AccelHalfKmh, -1.0, 1.0);
}

/// <summary>
/// 仪表块的布局微调。所有值以「度」为单位（字号缩放是无量纲倍数），只在绘制时应用，
/// 不参与任何判定/阈值。几何绑定的元素（俯仰梯、地平线、FPM、坡度尺、转向带）不在这里 ——
/// 它们要和真地平线对齐，给了缩放入口就会被调坏。
/// </summary>
public sealed class LayoutOptions
{
    // 速度带（读数框 / 目标三角 / 差值 / 加速度条一起走）
    public double SpeedOffsetX { get; set; }      // 水平（度），默认用 TapeOffsetDeg 再叠加
    public double SpeedOffsetY { get; set; }      // 上下（度）
    public double SpeedScale { get; set; } = 1.0; // 字号倍数 0.8–1.3

    // 高度带（含 V/S）
    public double AltOffsetX { get; set; }
    public double AltOffsetY { get; set; }
    public double AltScale { get; set; } = 1.0;

    // 航向带
    public double HeadingOffsetY { get; set; }
    public double HeadingScale { get; set; } = 1.0;

    // 数据块（G/AOA/FUEL/ALT）
    public double DataBlockOffsetY { get; set; }
    public double DataBlockScale { get; set; } = 1.0;

    // 导航行
    public double NavOffsetY { get; set; }
    public double NavScale { get; set; } = 1.0;

    // 构型提示（GEAR/FLAPS/BINGO）
    public double TransitOffsetY { get; set; }
    public double TransitScale { get; set; } = 1.0;

    // 编队块
    public double FormationOffsetY { get; set; }
    public double FormationScale { get; set; } = 1.0;
}

public sealed class HudOptions
{
    public HudColor Color { get; set; } = new(60, 255, 110);
    public HudColor WarnColor { get; set; } = new(255, 190, 60);
    public HudColor DangerColor { get; set; } = new(255, 60, 60);
    /// <summary>Theme token "poi" when the active color theme defines it (FFR-31MR/D uses
    /// accent); otherwise falls back to WarnColor (layout1/layout2 unchanged).</summary>
    public HudColor PoiColor { get; set; } = new(255, 190, 60);
    public bool ShowPitchLadder { get; set; } = true;
    public bool ShowHorizon { get; set; } = true;
    public bool ShowBankScale { get; set; } = true;
    public bool ShowSpeedTape { get; set; } = true;
    public bool ShowAltTape { get; set; } = true;
    public bool ShowHeadingTape { get; set; } = true;

    /// <summary>
    /// 俯仰梯 + 地平线 + 机头基准线的**用户上下偏移**（度，向上为正）。
    /// <para>与瞄准布局的自动下压（<c>aimDropDeg</c> × blend）叠加 ——
    /// 用户调到哪，瞄准布局也跟着偏同样的量，手感一致。</para>
    /// <para>只平移、不缩放：整块一起搬，机头基准线对准的刻度仍是当前俯仰，读数不错。
    /// 代价是平飞时 0° 线与真实地平线错开这个量（产品里瞄准布局压 5° 已经接受过）。</para>
    /// </summary>
    public double LadderOffsetYDeg { get; set; }

    /// <summary>仪表块的布局微调（度 / 字号倍数）。默认全零/1.0 = 和以前完全一致。</summary>
    public LayoutOptions Layout { get; } = new();

    /// <summary>
    /// 速度/长度的显示单位。**默认公制**，与改造前完全一致。
    /// <para>只被格式化函数读取；本类里所有判定、阈值、几何仍按 km/h 和米算。</para>
    /// </summary>
    public SpeedUnit SpeedUnit { get; set; } = SpeedUnit.Kmh;

    /// <summary>长度/距离的显示单位。同样只影响排版，不影响任何判定。</summary>
    public LengthUnit LengthUnit { get; set; } = LengthUnit.Metric;

    /// <summary>编队辅助：在航向带上标出友机方位与距离（只画友军，敌人永远不进这个列表）。</summary>
    public bool FormationAssist { get; set; }

    /// <summary>
    /// 编队模式：收掉俯仰梯 / 数据带 / 数值区 / 导航 / 构型，只留友机方位 + 最小自机读数
    /// （速度、高度、航向）。安全告警（地形/失速/超速）和击落播报仍然保留 —— 它们平时不显示，
    /// 触发时才出现，不占视野，但省掉会出人命。
    /// </summary>
    public bool FormationOnly { get; set; }

    /// <summary>0.8 engine experiment: draw formation assist through HudUnit/HudPresentationLayer.</summary>
    public bool UseEngineFormation { get; set; }

    /// <summary>0.8 engine experiment: draw speed/altitude tapes through HudDraw.Tape.</summary>
    public bool UseEngineTapes { get; set; }

    /// <summary>0.8 engine experiment: draw the data block through HudUnits.</summary>
    public bool UseEngineData { get; set; }

    /// <summary>0.8 engine experiment: draw core alerts through HudUnits.</summary>
    public bool UseEngineAlerts { get; set; }

    /// <summary>0.8 engine experiment: friendly/nav readouts through HudUnits.</summary>
    public bool UseEngineNavigation { get; set; }

    /// <summary>0.8 engine experiment: draw the heading tape through HudUnits.</summary>
    public bool UseEngineHeading { get; set; }

    /// <summary>0.8 engine experiment: draw FPM through HudUnits.</summary>
    public bool UseEngineFpm { get; set; }

    /// <summary>0.8 engine experiment: draw the bank scale through HudUnits.</summary>
    public bool UseEngineBankScale { get; set; }

    /// <summary>0.8 engine experiment: draw pitch ladder/horizon through HudUnits.</summary>
    public bool UseEngineAttitude { get; set; }

    /// <summary>0.8 engine experiment: draw bottom status/notice/config through HudUnits.</summary>
    public bool UseEngineStatus { get; set; }

    /// <summary>
    /// 编队状态提示（空 = 不显示）：到位时显示「编队完成」，解除时显示「编队已解除」。
    /// <para>只在事件发生后几秒内出现，不常驻 —— 常驻会变成噪音。</para>
    /// </summary>
    public string FormationNotice { get; set; } = "";

    /// <summary>友机标记用的颜色（与主色区分开，便于一眼辨认）。</summary>
    public HudColor FriendlyColor { get; set; } = new(120, 200, 255);

    /// <summary>
    /// 编队引导（只对最近一架友机）。null = 不画。
    /// 由宿主算好角度/距离/接近率，几何层只负责排版，不碰地图坐标。
    /// </summary>
    public FormationLead? Guide { get; set; }

    /// <summary>
    /// 长机模式的状态行（空 = 不画）。长机只报状态不给数字：
    /// 主行如 FORMATION / WINGMAN LATE，副行如 TURN R / ADD POWER。
    /// <para>长机不该看到"右转 12°"这种追人数字，那会诱导它去追僚机。</para>
    /// </summary>
    public string LeadStatusMain { get; set; } = "";

    /// <summary>
    /// 长机的僚机表：每行「W1 / 到位」「W2 / 掉队 480m」。空 = 不画。
    /// <para>主行只说整体（编队完整 / 僚机掉队），具体谁怎么样看这张表 ——
    /// 三人编队时一句话说不清，列表才能一眼扫完。</para>
    /// </summary>
    public List<(string Label, string State, bool Warn)> LeadWingRows { get; } = new();

    /// <summary>长机模式的副状态行（姿态偏差），空则不画。</summary>
    public string LeadStatusSub { get; set; } = "";

    /// <summary>主状态是否该用警告色（僚机掉队、距离过近、没设速度等）。</summary>
    public bool LeadStatusWarn { get; set; }

    /// <summary>
    /// 长机模式的速度条数据：当前真空速 / 目标真空速（按设定马赫换算）/ 差值。
    /// <para>长机不走僚机那套引导，但「我该飞多快」同样需要一眼看得出 —— 只留一句
    /// ADD POWER 的话，飞行员还得自己找空速表心算差多少。null = 不画。</para>
    /// </summary>
    public (double CurrentKmh, double TargetKmh, double DeltaKmh)? LeadSpeedBar { get; set; }

    /// <summary>长机转向辅助：有值就画坡度横带（只有长机模式会设它）。</summary>
    public TurnAssistCue? TurnAssist { get; set; }

    /// <summary>数据链收到的长机目标坡度（僚机侧）。有值就在航向带下面报一行「长机 R54°」。</summary>
    public double? LeadTargetBankDeg { get; set; }

    /// <summary>高度差是否为「保留的旧值」（链路断了但还没超过保留期）。</summary>
    public bool AltDiffStale { get; set; }

    /// <summary>垂直引导：误差（米，正 = 我偏低要爬）+ 建议升降率 + 数据是否过期。</summary>
    public VerticalCue? Vertical { get; set; }

    /// <summary>
    /// 编队引导的提示行：找不到长机时说明原因是哪一种。空 = 不画。
    /// <para>没有它的话，条件不满足时界面上一个像素都不会变，飞行员只能猜是功能坏了还是设置错了。</para>
    /// </summary>
    public string FormationHint { get; set; } = "";

    /// <summary>
    /// 僚机侧的「连的是哪个长机」：<c>长机 #48213 · 0.2s</c>。空 = 不画。
    /// <para>与 <see cref="FormationHint"/> 同一格（互斥）：有错误提示时先显示错误，
    /// 正常状态才显示这一行 —— 两者同时出现只会互相压字。</para>
    /// </summary>
    public string FormationLinkText { get; set; } = "";

    /// <summary>连接行是不是「新鲜」：true 用正常色，false 用警示色（包龄久 / 退化为地图友机）。</summary>
    public bool FormationLinkOk { get; set; } = true;

    /// <summary>
    /// 系统希望我飞的航向（度）。航向带上画一个琥珀色三角指过去。
    /// <para>nil = 不画（没有目标航向时，比如长机开了全向跟随）。</para>
    /// </summary>
    public double? TargetHeadingDeg { get; set; }

    /// <summary>
    /// POI 相对机头的水平方位角（度，+右 / -左，0 = 机头正对 POI）。由宿主从自机/POI 地图坐标
    /// 与当前航向算出；null = 没有激活的 POI（或无自机位置/航向）。布局1的 POI 方向竖线读它。
    /// </summary>
    public double? PoiRelBearingDeg { get; set; }

    /// <summary>
    /// 与对方的气压高度差（m）。正 = **对方比我高**（我该爬升）。
    /// null = 没有数据链数据（链路没开或对方没发），此时整行不画。
    /// <para>高度是 map_obj 里唯一没有的量，所以这一项只能来自数据链。</para>
    /// </summary>
    public double? AltDiffM { get; set; }

    /// <summary>本帧的友机相对方位与距离，由宿主（Program）每帧填充。</summary>
    public List<FriendlyContact> Friendlies { get; } = new();
    public bool ShowFpm { get; set; } = true;
    public bool ShowDataBlock { get; set; } = true;
    public bool ShowSourceLabel { get; set; } = true;
    /// <summary>开发调试：无视各显示开关，画出全部元素。</summary>
    public bool DebugShowAll { get; set; }
    /// <summary>Vertical trim for the flight path marker, degrees (positive = lower).</summary>
    public double FpmTrimDeg { get; set; }

    /// <summary>
    /// Aiming layout, toggled with the game's zoom key (Z): tapes move outwards, the pitch
    /// ladder drops towards the bottom, the bank scale stays put and the heading tape goes
    /// to the very top of the screen.
    /// </summary>
    public bool ZoomLayout { get; set; }

    /// <summary>
    /// 0..1 blend between the normal and the aiming layout, animated so the switch glides
    /// instead of snapping. ZoomLayout is the target flag; the render loop drives this.
    /// </summary>
    public double ZoomBlend { get; set; }

    /// <summary>True while the landing gear is in transit (retracting or extending).</summary>
    public bool GearTransitActive { get; set; }

    /// <summary>Text to blink: "GEAR DOWN" or "GEAR UP".</summary>
    public string GearTransitText { get; set; } = "";

    /// <summary>True while the flaps are moving.</summary>
    public bool FlapsTransitActive { get; set; }

    /// <summary>Text to blink: "FLAPS DOWN" or "FLAPS UP".</summary>
    public string FlapsTransitText { get; set; } = "";

    /// <summary>True while the airbrake is moving.</summary>
    /// <summary>Preview helper: render only the alert boxes (STALL/AOA/BINGO/REDUCE SPEED/PULL UP).</summary>
    public bool OnlyAlerts { get; set; }

    /// <summary>Preview helper: render only the GEAR/FLAPS/AIRBRAKE boxes.</summary>
    public bool OnlyConfigBoxes { get; set; }

    /// <summary>SPLASH 播报主文字（"SPLASH"），空 = 不显示。</summary>
    public string SplashMain { get; set; } = "";

    /// <summary>SPLASH 副文字（被击落的目标名）。</summary>
    public string SplashSub { get; set; } = "";

    /// <summary>SPLASH 透明度（0..1，淡入淡出由渲染循环驱动）。</summary>
    public double SplashAlpha { get; set; }

    /// <summary>A-10 family: split-aileron deceleron brake, so the box must not blink.</summary>
    public bool DeceleronAirbrake { get; set; }

    /// <summary>Text of the steady airbrake box ("AIRBRAKE" / "AIR BRAKE" for the A-10 family).</summary>
    public string AirbrakeSteadyText { get; set; } = "AIRBRAKE";

    public bool AirbrakeTransitActive { get; set; }

    /// <summary>Text to blink: "AIRBRAKE OUT" or "AIRBRAKE IN".</summary>
    public string AirbrakeTransitText { get; set; } = "";

    /// <summary>Short green confirmation right after the gear reaches its position.</summary>
    public bool GearConfirmActive { get; set; }

    /// <summary>Gear reports fully down: steady readout, no transition needed.</summary>
    public bool GearDownSteady { get; set; }

    /// <summary>Show the raw configuration channel values and derived flags.</summary>
    public bool ConfigDebug { get; set; }

    /// <summary>Lines of the configuration debug block (already formatted).</summary>
    public string[] ConfigDebugLines { get; set; } = System.Array.Empty<string>();

    /// <summary>"GEAR DOWN" / "GEAR UP" for the confirmation box.</summary>
    public string GearConfirmText { get; set; } = "";

    /// <summary>True when the airbrake is deployed but not moving (steady box).</summary>
    public bool AirbrakeDeployed { get; set; }

    /// <summary>Full roll angle in degrees (-180..180), used for the upright/inverted sign.</summary>
    public double RollFullDeg { get; set; }

    /// <summary>True when the aircraft is more than 90 deg rolled (belly up).</summary>
    public bool Inverted { get; set; }

    /// <summary>True when the flaps are settled at a non-zero position (steady box).</summary>
    public bool FlapsDeployed { get; set; }

    /// <summary>Flaps position shown in the steady box.</summary>
    public string FlapsSteadyText { get; set; } = "";

    /// <summary>Estimated fuel endurance in seconds (-1 = unknown).</summary>
    public double EnduranceSeconds { get; set; } = -1;

    /// <summary>0 = no stall warning, 1 = approaching stall (amber), 2 = stalled (red).</summary>
    public int StallWarnLevel { get; set; }

    /// <summary>True while the speed exceeds the active limit (drives the red readout and boxes).</summary>
    public bool OverspeedAlert { get; set; }
    /// <summary>Terrain-impact prediction alert (layout1 Cross overlay; separate from PULL UP).</summary>
    public bool TerrainImpactAlert { get; set; }
    /// <summary>Predicted TTI (s) of the terrain-impact alert; NaN when not alerting.</summary>
    public double TerrainImpactTtiS { get; set; } = double.NaN;
    /// <summary>User lead time n (s) in effect for the terrain-impact blink ramp.</summary>
    public double TerrainImpactLeadS { get; set; } = 8.0;

    /// <summary>Mach threshold for the manual overspeed warning.</summary>
    public double OverspeedMach { get; set; } = 1.8;

    /// <summary>IAS above which the speed readout turns red (km/h).</summary>
    public double OverspeedKmh { get; set; } = 1400;

    /// <summary>Longitudinal acceleration in m/s^2, derived from dTAS/dt.</summary>
    public double AccelMs2 { get; set; }

    /// <summary>
    /// 编队目标速度（真空速）。由 <c>AddFormationGuidance</c> 写入，<c>AddFormationReadout</c>
    /// 拿去在速度带上画琥珀三角 —— 原来这个值只喂给下面那条独立横条，横条一删就没了来源。
    /// </summary>
    public double? FormationTargetKmh { get; set; }

    /// <summary>Preview helper: keep the transit boxes visible instead of blinking.</summary>
    public bool ForceTransitVisible { get; set; }

    /// <summary>Blink an AOA-over-limit warning.</summary>
    public bool AoaWarnAlert { get; set; }

    /// <summary>Blink a bingo-fuel warning.</summary>
    public bool BingoFuelAlert { get; set; }

    /// <summary>Sign convention for the lateral flight-path offset (+1 / -1).</summary>
    public int FpmAosSign { get; set; } = -1;

    /// <summary>True when the aircraft reports a radio altimeter and is about to hit the ground.</summary>
    public bool PullUpAlert { get; set; }

    /// <summary>True for a sustained high descent rate at low altitude (estimate-based warning).</summary>
    public bool SinkRateAlert { get; set; }

    /// <summary>
    /// 轻量提示行（空 = 不画）：一次性校准/自检结果用，2.5 s 后自己消失。
    /// <para>★ 不复用击杀 splash 队列：splash 是「击落」播报，有动画和优先级，
    /// 一套东西两种用途会互相挤掉。</para>
    /// </summary>
    public string NoticeText { get; set; } = "";

    /// <summary>提示到期时刻（<see cref="System.Environment.TickCount64"/>）。过期的提示不画。</summary>
    public long NoticeUntilTicks { get; set; }

    /// <summary>提示是否用警告色（失败=琥珀，成功=主色）。</summary>
    public bool NoticeWarn { get; set; }

    /// <summary>显示一条 HUD 提示（覆盖上一条，2.5 s 过期）。任一位置线程都可调用。</summary>
    public void ShowNotice(string text, bool warn, int durationMs = 2500)
    {
        NoticeText = text ?? "";
        NoticeWarn = warn;
        NoticeUntilTicks = Environment.TickCount64 + Math.Max(0, durationMs);
    }

    /// <summary>Map grid cell under the aircraft, e.g. "F6" (empty when unknown).</summary>
    public string GridText { get; set; } = "";

    /// <summary>True when the aircraft is close to the playable map edge.</summary>
    public bool EdgeWarning { get; set; }

    /// <summary>Arrow pointing back towards the map centre (relative to the nose).</summary>
    public string EdgeArrow { get; set; } = "";
    /// <summary>Relative bearing (deg, clockwise from nose) to the map centre when EdgeWarning is active.</summary>
    public double? EdgeRelativeDeg { get; set; }

    /// <summary>True when the nearest enemy airfield is inside the alert radius (blinking box).</summary>
    public bool EnemyAirfieldAlert { get; set; }

    /// <summary>Navigation readouts for the nearest friendly / enemy airfield.</summary>
    public string NavFriendly { get; set; } = "";
    public string NavEnemy { get; set; } = "";
    /// <summary>Nearest airfield data for direction-arrow layouts (null when unknown / no compass).</summary>
    public double? AirfieldFriendlyDistM { get; set; }
    public double? AirfieldFriendlyRelDeg { get; set; }
    public double? AirfieldEnemyDistM { get; set; }
    public double? AirfieldEnemyRelDeg { get; set; }

    /// <summary>Two nearest friendly ground units, e.g. "AA ↗ 83° 3.1km".</summary>
    public string NavUnit1 { get; set; } = "";
    public string NavUnit2 { get; set; } = "";

    /// <summary>Value shown on the altitude tape (barometric or radar altitude, chosen by the app).</summary>
    public double AltTapeM { get; set; }

    /// <summary>True when <see cref="AltTapeM"/> is a radar (above-ground) altitude.</summary>
    public bool AltTapeIsRadar { get; set; }

    /// <summary>Degraded mode: hide everything that depends on attitude.</summary>
    public bool BodyFixedOnly { get; set; }

    public HudOptions Clone() => (HudOptions)MemberwiseClone();
}

/// <summary>
/// Builds screen-space primitives for the HUD.
///
/// Everything is laid out in *degrees relative to the boresight* and converted with
/// the calibrated px/degree, so 1080p and 4K produce an identical silhouette and the
/// symbology stays locked to the world horizon instead of the pixel grid.
/// Pure maths: no graphics API, so it can be previewed and unit tested.
/// </summary>
public sealed class HudGeometry
{
    private const double Deg2Rad = Math.PI / 180.0;

    // Layout anchors, in degrees of view angle.
    private const double TapeOffsetDeg = 12.0;   // horizontal distance from boresight to tapes
    private const double TapeHalfSpanDeg = 6.2;  // vertical half-height of the tapes
    private const double HeadingOffsetDeg = 12.5; // above boresight
    private const double HeadingHalfSpanDeg = 6.0;
    private const double BankRadiusDeg = 8.6;

    // Pitch ladder / horizon shape (degrees of view angle).
    private const double LadderWideHalfDeg = 5.4;    // ±10° rungs (the long ones)
    private const double LadderNarrowHalfDeg = 3.2;  // all other rungs
    private const double LadderGapDeg = 1.8;         // centre gap of each rung
    private const double LadderLabelGapDeg = 0.40;   // rung end → number
    private const double LadderHookDeg = 0.55;       // hook tick height at the rung ends
    private const double HorizonGapDeg = 2.4;        // centre gap of the horizon line
    // Nose reference: fixed short lines at the ladder anchor (screen-horizontal, no roll).
    // Their inner end is exactly where the horizon line ends, so in level flight the horizon
    // and the two reference lines read as one continuous long line.
    private const double NoseRefInnerDeg = 7.4;
    private const double NoseRefOuterDeg = 8.8;

    // Aiming (zoom) layout overrides.

    private readonly HudOptions _opt;
    private readonly HudCalibration _cal;

    // Per-build layout values (the geometry object is only used from the render thread).
    private double _tapeOffsetDeg = TapeOffsetDeg;
    private double _speedOffsetDeg = TapeOffsetDeg;
    private double _altOffsetDeg = TapeOffsetDeg;
    private double _headingOffsetDeg = HeadingOffsetDeg;
    private double _ladderCenterOffsetPx;
    private double _blend;
    private double _bankRadiusDeg = BankRadiusDeg;
    private double _bankCenterUpPx;

    public HudGeometry(HudOptions opt, HudCalibration cal)
    {
        _opt = opt;
        _cal = cal;
    }

    /// <summary>0.6 自定义：动画模块的 source/gain/offset 从这里求值；null = 使用原姿态。</summary>
    public WtHud.Customization.HudCustomizationSet? Customization { get; set; }
    public WtHud.Customization.HudEvalContext? CustomContext { get; set; }

    private double ModuleParam(string moduleId, string key, double fallback)
    {
        var modules = Customization?.EffectiveLayout?.Modules;
        if (modules is not null && modules.TryGetValue(moduleId, out var module)
            && module.Parameters.TryGetValue(key, out var value) && double.IsFinite(value))
            return value;
        var catalogDefault = WtHud.Customization.HudAnimationModuleCatalog.DefaultFor(moduleId, key, double.NaN);
        return double.IsFinite(catalogDefault) ? catalogDefault : fallback;
    }

    private bool ModuleEnabled(string moduleId)
    {
        var modules = Customization?.EffectiveLayout?.Modules;
        return modules is null
            || (modules.TryGetValue(moduleId, out var module) && module.Enabled);
    }

    private void AddCustomModule(List<HudPrim> prims, string moduleId, ModuleDrawContext c)
    {
        var layout = Customization?.EffectiveLayout;
        if (layout is null || !layout.Modules.TryGetValue(moduleId, out var module)
            || module.Kind != WtHud.Customization.HudModuleKind.Custom) return;

        double mx = module.Parameters.GetValueOrDefault("xDeg");
        double my = module.Parameters.GetValueOrDefault("yDeg");
        if (module.Elements.Count == 0)
        {
            DrawCustomPart(prims, moduleId, "value", module, null, c, mx, my);
            return;
        }

        foreach (var (elementId, element) in module.Elements)
            DrawCustomPart(prims, moduleId, elementId, module, element, c,
                mx + element.Offset.X, my + element.Offset.Y);
    }

    private void DrawCustomPart(List<HudPrim> prims, string moduleId, string partId,
                                WtHud.Customization.HudModuleDef module, WtHud.Customization.HudElementDef? element,
                                ModuleDrawContext c, double xDeg, double yDeg)
    {
        double Param(string key, double fallback)
        {
            if (element is not null && element.Parameters.TryGetValue(key, out var local)) return local;
            return module.Parameters.GetValueOrDefault(key, fallback);
        }
        bool HasParam(string key) =>
            (element is not null && element.Parameters.ContainsKey(key)) || module.Parameters.ContainsKey(key);

        double fontSize = Param("fontSize", 16);
        double width = Param("widthDeg", 10) * c.PxDeg;
        double height = Param("heightDeg", 2) * c.PxDeg;
        double radius = Param("radiusDeg", 2) * c.PxDeg;
        double lineWidth = Param("lineWidth", 1);
        var screenSpace = string.Equals(module.Space, "screen", StringComparison.OrdinalIgnoreCase);
        double px, py;
        if (screenSpace)
        {
            fontSize *= module.Scale;
            width *= module.Scale;
            height *= module.Scale;
            radius *= module.Scale;
            var anchor = module.Anchor ?? WtHud.Customization.HudAnchor.Center;
            px = AnchorCenterX(anchor, c.Width, width) + (xDeg + module.Offset.X) * c.PxDeg;
            py = AnchorCenterY(anchor, c.Height, height) + (yDeg + module.Offset.Y) * c.PxDeg;
        }
        else
        {
            var groupAnchor = GroupAnchor(module.Group);
            if (groupAnchor is { } ga)
            {
                px = AnchorCenterX(ga, c.Width, width) + xDeg * c.PxDeg;
                py = AnchorCenterY(ga, c.Height, height) + yDeg * c.PxDeg;
            }
            else
            {
                px = c.Cx + xDeg * c.PxDeg;
                py = c.Cy + yDeg * c.PxDeg;
            }
        }
        var color = _opt.Color;
        var anim = element?.Animation ?? module.Animation;
        double animScale = 1.0;
        double animOpacity = 1.0;
        if (anim?.Keyframes.Count > 0)
        {
            var frames = anim.Keyframes;
            double duration = 0;
            foreach (var frame in frames) duration = Math.Max(duration, frame.Time);
            if (duration > 0.001)
            {
                double t = Environment.TickCount64 / 1000.0 % duration;
                var prev = frames[0];
                var next = frames[^1];
                foreach (var frame in frames)
                {
                    if (frame.Time <= t) prev = frame;
                    if (frame.Time >= t) { next = frame; break; }
                }
                double span = Math.Max(0.0001, next.Time - prev.Time);
                double k = Math.Clamp((t - prev.Time) / span, 0, 1);
                k = prev.Easing switch
                {
                    "easeIn" => k * k,
                    "easeOut" => 1 - (1 - k) * (1 - k),
                    "easeInOut" => k * k * (3 - 2 * k),
                    _ => k,
                };
                px += (prev.X + (next.X - prev.X) * k) * c.PxDeg;
                py += (prev.Y + (next.Y - prev.Y) * k) * c.PxDeg;
                animScale = prev.Scale + (next.Scale - prev.Scale) * k;
                animOpacity = Math.Clamp(prev.Opacity + (next.Opacity - prev.Opacity) * k, 0, 1);
                width *= animScale;
                height *= animScale;
                radius *= animScale;
                fontSize *= animScale;
                color = Fade(color, animOpacity);
            }
        }
        var animate = anim is not null && !string.IsNullOrEmpty(anim.Mode) && !anim.Mode.Equals("none", StringComparison.OrdinalIgnoreCase);
        if (animate && !string.IsNullOrWhiteSpace(anim!.Condition) && CustomContext is not null)
        {
            var spec = new WtHud.Customization.HudVisibilitySpec { Expression = anim.Condition };
            animate = WtHud.Customization.HudVisibilityResolver.Resolve(spec, CustomContext);
        }
        if (animate && anim is not null)
        {
            double t = Environment.TickCount64 / 1000.0 * Math.Max(0.01, anim.Speed);
            double phase = anim.Mode.Equals("blink", StringComparison.OrdinalIgnoreCase)
                ? (t % 2.0 < 1.0 ? 1.0 : 0.0)
                : 0.5 + 0.5 * Math.Sin(t * Math.PI * 2.0);
            double alpha = Math.Clamp(anim.Min + (anim.Max - anim.Min) * phase, 0, 1);
            color = Fade(_opt.Color, alpha);
        }
        var shape = element?.Slots.TryGetValue("shape", out var es) == true
            ? es.Text?.Literal ?? "text"
            : module.Slots.TryGetValue("shape", out var ms) ? ms.Text?.Literal ?? "text" : "text";
        var textSpec = element?.Slots.TryGetValue("value", out var ev) == true
            ? ev.Text
            : module.Slots.TryGetValue("value", out var mv) ? mv.Text : null;
        var text = textSpec is null
            ? ""
            : CustomContext is null
                ? textSpec.Literal ?? ""
                : WtHud.Customization.HudTextResolver.Resolve(textSpec, CustomContext, textSpec.Literal ?? "");

        void Add(HudPrim prim, string slotId)
        {
            prim.ModuleId = moduleId;
            prim.SlotId = element is null ? slotId : partId + "." + slotId;
            prims.Add(prim);
        }

        string? SlotText(string key)
        {
            if (element?.Slots.TryGetValue(key, out var es) == true) return es.Text?.Literal;
            return module.Slots.TryGetValue(key, out var ms) ? ms.Text?.Literal : null;
        }
        string? SlotResolved(string key)
        {
            HudTextSpec? spec = element?.Slots.TryGetValue(key, out var es) == true ? es.Text
                : module.Slots.TryGetValue(key, out var ms) ? ms.Text : null;
            if (spec is null) return null;
            return CustomContext is null ? spec.Literal : HudTextResolver.Resolve(spec, CustomContext, spec.Literal ?? "");
        }
        double ResolveRotation()
        {
            WtHud.Customization.HudTextSpec? spec = element?.Slots.TryGetValue("rotation", out var es) == true
                ? es.Text
                : module.Slots.TryGetValue("rotation", out var ms) ? ms.Text : null;
            if (spec is not null
                && (!string.IsNullOrWhiteSpace(spec.Expression) || !string.IsNullOrWhiteSpace(spec.Literal)))
                return EvalNumber(spec);
            return Param("rotationDeg", 0);
        }
        var rotationDeg = ResolveRotation();
        var rot = rotationDeg * Math.PI / 180.0;
        var rcos = Math.Cos(rot);
        var rsin = Math.Sin(rot);
        (double X, double Y) Rot(double x, double y)
        {
            if (Math.Abs(rotationDeg) < 1e-9) return (x, y);
            var dx = x - px;
            var dy = y - py;
            return (px + dx * rcos - dy * rsin, py + dx * rsin + dy * rcos);
        }
        var dashPx = Math.Max(0, Param("dashDeg", 0)) * c.PxDeg;
        var gapPx = Math.Max(0, Param("gapDeg", 0)) * c.PxDeg;
        void AddDashLine(double x1, double y1, double x2, double y2, double lw, string slot = "shape")
        {
            (x1, y1) = Rot(x1, y1);
            (x2, y2) = Rot(x2, y2);
            if (dashPx <= 0.01 || gapPx <= 0.01)
            {
                Add(new HudPrim { Kind = HudPrimKind.Line, Width = lw, Color = color, Points = { (x1, y1), (x2, y2) } }, slot);
                return;
            }
            var dx = x2 - x1;
            var dy = y2 - y1;
            var length = Math.Sqrt(dx * dx + dy * dy);
            if (length <= 0.001) return;
            var ux = dx / length;
            var uy = dy / length;
            for (var at = 0.0; at < length; at += dashPx + gapPx)
            {
                var end = Math.Min(length, at + dashPx);
                Add(new HudPrim
                {
                    Kind = HudPrimKind.Polyline, Width = lw, Color = color, Closed = false,
                    Points = { (x1 + ux * at, y1 + uy * at), (x1 + ux * end, y1 + uy * end) },
                }, slot);
            }
        }
        void AddPolylinePoints(IReadOnlyList<(double X, double Y)> points, double lw, bool closed, string slot = "shape", bool filled = false)
        {
            if (points.Count < 2) return;
            if (dashPx > 0.01 && gapPx > 0.01)
            {
                var count = closed ? points.Count : points.Count - 1;
                for (var i = 0; i < count; i++)
                {
                    var a = points[i];
                    var b = points[(i + 1) % points.Count];
                    AddDashLine(a.X, a.Y, b.X, b.Y, lw, slot);
                }
                return;
            }
            var prim = new HudPrim { Kind = HudPrimKind.Polyline, Width = lw, Color = color, Closed = closed, Filled = filled && closed };
            foreach (var (x, y) in points)
            {
                var (rx, ry) = Rot(x, y);
                prim.Points.Add((rx, ry));
            }
            if (closed && prim.Points.Count > 0) prim.Points.Add(prim.Points[0]);
            Add(prim, slot);
        }
        List<(double X, double Y)> ParsePointList(string? raw)
        {
            var result = new List<(double X, double Y)>();
            if (string.IsNullOrWhiteSpace(raw)) return result;
            foreach (var token in raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = token.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length < 2) continue;
                if (double.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out var x)
                    && double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var y))
                    result.Add((px + x * c.PxDeg, py + y * c.PxDeg));
            }
            return result;
        }

        switch (shape)
        {
            case "line":
                AddDashLine(px - width / 2, py, px + width / 2, py, lineWidth);
                break;
            case "circle":
                Add(new HudPrim { Kind = HudPrimKind.Circle, Radius = radius, Width = lineWidth,
                    Filled = Param("filled", 0) > 0.5, Color = color, Points = { (px, py) } }, "shape");
                break;
            case "cross":
                AddDashLine(px - width / 2, py, px + width / 2, py, lineWidth);
                AddDashLine(px, py - height / 2, px, py + height / 2, lineWidth);
                break;
            case "box":
                AddPolylinePoints(new[]
                {
                    (px - width / 2, py - height / 2), (px + width / 2, py - height / 2),
                    (px + width / 2, py + height / 2), (px - width / 2, py + height / 2),
                }, lineWidth, closed: true, filled: Param("filled", 0) > 0.5);
                break;
            case "polyline":
            {
                var pts = ParsePointList(SlotText("points"));
                var closed = Param("closed", 0) > 0.5;
                AddPolylinePoints(pts, lineWidth, closed, filled: closed && Param("filled", 0) > 0.5);
                break;
            }
            case "tape":
            {
                var value = EvalNumber(textSpec);
                var minValue = Param("min", -1e9);
                var maxValue = Param("max", 1e9);
                var tickStep = Math.Max(0.0001, Param("tickStep", 1));
                var labelStep = Math.Max(tickStep, Param("labelStep", 5));
                var pxPerUnit = Math.Max(0.01, Param("pixelsPerUnit", 30));
                var halfHeight = Math.Max(10, Param("heightDeg", 25) * c.PxDeg / 2);
                var tickLen = Math.Max(0, Param("tickLenDeg", 0.9)) * c.PxDeg;
                var majorTickLen = Param("majorTickLenDeg", 0);
                var majorTickLenPx = majorTickLen > 0 ? majorTickLen * c.PxDeg : tickLen * 1.6;
                var tickDir = Param("tickDir", -1) >= 0 ? 1 : -1;
                var labelGapPx = Math.Max(0, Param("labelGapDeg", 0.35)) * c.PxDeg;
                var labelFormat = SlotText("labelFormat") ?? "0.##";
                var unit = SlotResolved("unit");
                var secondary = SlotResolved("secondary");
                var showCurrent = Param("showCurrent", 0) > 0.5;
                var showUnit = Param("showUnit", 0) > 0.5;
                var showSecondary = Param("showSecondary", 0) > 0.5;
                var tapeFont = fontSize;
                AddDashLine(px, py - halfHeight, px, py + halfHeight, lineWidth);
                var first = Math.Ceiling((value - halfHeight / pxPerUnit) / tickStep) * tickStep;
                for (var t = first; t <= value + halfHeight / pxPerUnit + 1e-9; t += tickStep)
                {
                    if (t < minValue - 1e-9 || t > maxValue + 1e-9) continue;
                    var y = py + (value - t) * pxPerUnit;
                    if (y < py - halfHeight - 0.5 || y > py + halfHeight + 0.5) continue;
                    var labeled = Math.Abs(t / labelStep - Math.Round(t / labelStep)) < 0.01;
                    var len = labeled ? majorTickLenPx : tickLen;
                    AddDashLine(px, y, px + tickDir * len, y, lineWidth);
                    if (!labeled) continue;
                    var label = t.ToString(labelFormat, CultureInfo.InvariantCulture);
                    Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text, Text = label,
                        Align = tickDir < 0 ? HudAlign.Right : HudAlign.Left,
                        FontSize = tapeFont, Color = color,
                        Points = { (px + tickDir * (len + labelGapPx), y) },
                    }, "ticks");
                }
                if (showCurrent)
                {
                    var bw = 6.0 * c.PxDeg;
                    var bh = 2.0 * c.PxDeg;
                    AddPolylinePoints(new[]
                    {
                        (px - bw / 2, py - bh / 2), (px + bw / 2, py - bh / 2),
                        (px + bw / 2, py + bh / 2), (px - bw / 2, py + bh / 2),
                    }, lineWidth, closed: true);
                    Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text, Text = value.ToString(labelFormat, CultureInfo.InvariantCulture),
                        Align = HudAlign.Center, FontSize = tapeFont, Color = color, Points = { (px, py) },
                    }, "value");
                }
                if (showUnit && !string.IsNullOrWhiteSpace(unit))
                {
                    Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text, Text = unit!, Align = HudAlign.Center,
                        FontSize = tapeFont * 0.8, Color = Fade(color, 0.7),
                        Points = { (px, py + halfHeight + 1.2 * c.PxDeg) },
                    }, "unit");
                }
                if (showSecondary && !string.IsNullOrWhiteSpace(secondary))
                {
                    Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text, Text = secondary!, Align = HudAlign.Center,
                        FontSize = tapeFont * 0.8, Color = Fade(color, 0.7),
                        Points = { (px + 3.0 * c.PxDeg, py + halfHeight * 0.5) },
                    }, "secondary");
                }
                break;
            }
            case "ring":
            {
                var dialRadius = Math.Max(4, Param("radiusDeg", 3.2) * c.PxDeg);
                var minValue = Param("min", 0);
                var maxValue = Param("max", 100);
                var startAngle = Param("startAngle", -135);
                var sweepAngle = Param("sweepAngle", 270);
                var tickCount = Math.Clamp((int)Math.Round(Param("ticks", 12)), 2, 72);
                Add(new HudPrim { Kind = HudPrimKind.Circle, Radius = dialRadius, Width = lineWidth,
                    Color = color, Points = { (px, py) } }, "shape");
                for (var i = 0; i <= tickCount; i++)
                {
                    var a = (startAngle + sweepAngle * i / tickCount) * Math.PI / 180.0;
                    var inner = dialRadius * 0.82;
                    var outer = dialRadius * (i % 3 == 0 ? 0.98 : 0.92);
                    Add(new HudPrim { Kind = HudPrimKind.Line, Width = lineWidth, Color = color,
                        Points =
                        {
                            (px + Math.Cos(a) * inner, py + Math.Sin(a) * inner),
                            (px + Math.Cos(a) * outer, py + Math.Sin(a) * outer),
                        } }, "shape");
                }
                var value = EvalNumber(textSpec);
                var span = Math.Max(0.0001, maxValue - minValue);
                var fraction = Math.Clamp((value - minValue) / span, 0, 1);
                var needleAngle = (startAngle + sweepAngle * fraction) * Math.PI / 180.0;
                Add(new HudPrim { Kind = HudPrimKind.Line, Width = Math.Max(1.5, lineWidth * 1.5), Color = color,
                    Points =
                    {
                        (px, py),
                        (px + Math.Cos(needleAngle) * dialRadius * 0.76,
                         py + Math.Sin(needleAngle) * dialRadius * 0.76),
                    } }, "shape");
                Add(new HudPrim { Kind = HudPrimKind.Circle, Radius = Math.Max(2, dialRadius * 0.08),
                    Width = lineWidth, Color = color, Points = { (px, py) } }, "shape");
                if (!string.IsNullOrWhiteSpace(text))
                    Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text, Text = text, Align = HudAlign.Center,
                        FontSize = fontSize * 0.85, Color = color, Points = { (px, py + dialRadius * 0.42) },
                    }, "value");
                break;
            }
            case "ringTape":
            {
                // Upright pseudo-3D ring tape; shares the same projection as the 1.0 RingTape unit.
                var design = c.PxDeg / 16.0;
                var ringPrims = new List<HudPrim>();
                WtHud.Engine.HudDraw.RingTape(ringPrims, new WtHud.Engine.HudRingTapeSpec
                {
                    Value = EvalNumber(textSpec),
                    Min = Param("min", 0),
                    Max = Param("max", 360),
                    Wrap = Param("wrap", 360),
                    CenterX = px,
                    CenterY = py,
                    RadiusPx = Math.Max(1, radius),
                    DeflectionPx = Param("deflectionPx", 64) * design,
                    VisibleStartDeg = Param("visibleStartDeg", 0),
                    VisibleEndDeg = Param("visibleEndDeg", 360),
                    CurrentAngleDeg = Param("currentAngleDeg", 30),
                    ValueAngleDeg = HasParam("valueAngleDeg") ? Param("valueAngleDeg", 30) : double.NaN,
                    ValueOffsetXPx = Param("valueOffsetX", 0) * design,
                    ValueOffsetYPx = Param("valueOffsetY", 0) * design,
                    AnglePerUnitDeg = Param("anglePerUnitDeg", 1.0),
                    TickStep = Param("tickStep", 15),
                    LabelStep = Param("labelStep", 45),
                    MajorTickStep = Param("majorTickStep", Param("labelStep", 45)),
                    TickLenPx = Param("tickLenDeg", 0.55) * c.PxDeg,
                    MajorTickLenPx = Param("majorTickLenDeg", 0.95) * c.PxDeg,
                    EmphasisTickLenPx = Param("emphasisTickLenDeg", 0) * c.PxDeg,
                    MajorTickLineWidth = Param("majorTickLineWidth", 0) * design,
                    EmphasisTickLineWidth = Param("emphasisTickLineWidth", 0) * design,
                    EmphasisTickStep = Param("emphasisTickStep", 0),
                    EmphasisCount = (int)Math.Round(Param("emphasisCount", 4)),
                    EmphasisGapDeg = Param("emphasisGapDeg", 2.0),
                    TickHorizontal = Param("tickHorizontal", 1) > 0.5,
                    TickOrientation = SlotText("tickOrientation") ?? "",
                    TickAngleDeg = Param("tickAngleDeg", 0),
                    TickDirection = Param("tickDirection", 1) >= 0 ? 1 : -1,
                    LabelDirection = Param("labelDirection", 1) >= 0 ? 1 : -1,
                    ValueDirection = Param("valueDirection", 1) >= 0 ? 1 : -1,
                    LabelGapPx = Param("labelGapDeg", 0.45) * c.PxDeg,
                    LabelOffsetPx = Param("labelOffsetDeg", 0) * c.PxDeg,
                    FontSize = fontSize * Param("fontScale", 0.95),
                    LabelFormat = SlotText("labelFormat") ?? "0",
                    LabelAlign = (SlotText("labelAlign") ?? "center").ToLowerInvariant() switch
                    {
                        "left" => HudAlign.Left,
                        "right" => HudAlign.Right,
                        _ => HudAlign.Center,
                    },
                    LineWidth = lineWidth * design,
                    TickLineWidth = Param("tickLineWidth", lineWidth * 0.7) * design,
                    Color = color,
                    ModuleId = moduleId,
                    SlotId = element is null ? "value" : partId + ".shape",
                    ShowSpine = Param("showSpine", 1) > 0.5,
                    ShowTicks = Param("showTicks", 1) > 0.5,
                    ShowLabels = Param("showLabels", 1) > 0.5,
                    ShowValue = Param("showValue", 1) > 0.5,
                    ValueBox = Param("valueBox", 1) > 0.5,
                    HideCurrentLabel = Param("hideCurrentLabel", 1) > 0.5,
                    ValueGapPx = Param("valueGapDeg", 1.8) * c.PxDeg,
                    ValueFontSize = fontSize * Param("valueFontScale", 1.15),
                    ValueBoxLineWidth = Param("valueBoxLineWidth", lineWidth * 1.15) * design,
                    Perspective = Param("perspective", 0.25),
                    FarFade = Param("farFade", 0.45),
                    Glow = Param("glow", 1) > 0.5,
                    GlowWidth = Param("glowWidth", 4.2),
                    GlowAlpha = Param("glowAlpha", 0.16),
                    GlowLayers = (int)Math.Round(Param("glowLayers", 2)),
                });
                if (Math.Abs(rotationDeg) > 1e-9)
                {
                    foreach (var prim in ringPrims)
                    {
                        for (var pi = 0; pi < prim.Points.Count; pi++)
                            prim.Points[pi] = Rot(prim.Points[pi].X, prim.Points[pi].Y);
                    }
                }
                // Do not map these prims to the element's "shape" slot: HudCustomizationRenderer
                // resolves every text prim in a slot to the slot's text (which would replace
                // the numeric ring labels with the literal "ringTape").
                foreach (var prim in ringPrims) Add(prim, "ring");
                break;
            }
            default:
                Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = text, Align = HudAlign.Center,
                    FontSize = fontSize, Color = color, Points = { (px, py) },
                }, "value");
                break;
        }
    }

    private double EvalNumber(WtHud.Customization.HudTextSpec? spec)
    {
        if (spec is null) return 0;
        if (!string.IsNullOrWhiteSpace(spec.Expression))
        {
            try
            {
                if (CustomContext is { } context)
                    return WtHud.Customization.HudExpression.CompileCached(spec.Expression, context.Variables?.Keys)
                        .Evaluate(context).AsNumber();
            }
            catch { }
        }
        if (spec.Literal is not null
            && double.TryParse(spec.Literal, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var literal))
            return literal;
        return 0;
    }

    private WtHud.Customization.HudAnchor? GroupAnchor(string groupPath)
    {
        if (!WtHud.Customization.HudLayoutResolver.TrySplit(groupPath, out var gid, out _)) return null;
        if (gid is "top" or "middle" or "bottom") return null;
        var layout = Customization?.EffectiveLayout;
        if (layout is null || !layout.Groups.TryGetValue(gid, out var group)) return null;
        return group.Anchor == WtHud.Customization.HudAnchor.Center ? null : group.Anchor;
    }

    private static double AnchorCenterX(WtHud.Customization.HudAnchor anchor, double screenWidth, double itemWidth) => anchor switch
    {
        WtHud.Customization.HudAnchor.TopLeft or WtHud.Customization.HudAnchor.MiddleLeft or WtHud.Customization.HudAnchor.BottomLeft => itemWidth / 2.0,
        WtHud.Customization.HudAnchor.TopCenter or WtHud.Customization.HudAnchor.Center or WtHud.Customization.HudAnchor.BottomCenter => screenWidth / 2.0,
        _ => screenWidth - itemWidth / 2.0,
    };

    private static double AnchorCenterY(WtHud.Customization.HudAnchor anchor, double screenHeight, double itemHeight) => anchor switch
    {
        WtHud.Customization.HudAnchor.TopLeft or WtHud.Customization.HudAnchor.TopCenter or WtHud.Customization.HudAnchor.TopRight => itemHeight / 2.0,
        WtHud.Customization.HudAnchor.MiddleLeft or WtHud.Customization.HudAnchor.Center or WtHud.Customization.HudAnchor.MiddleRight => screenHeight / 2.0,
        _ => screenHeight - itemHeight / 2.0,
    };

    private static double AnchorX(WtHud.Customization.HudAnchor anchor, double width) => anchor switch
    {
        WtHud.Customization.HudAnchor.TopLeft or WtHud.Customization.HudAnchor.MiddleLeft or WtHud.Customization.HudAnchor.BottomLeft => 0,
        WtHud.Customization.HudAnchor.TopCenter or WtHud.Customization.HudAnchor.Center or WtHud.Customization.HudAnchor.BottomCenter => width / 2.0,
        _ => width,
    };

    private static double AnchorY(WtHud.Customization.HudAnchor anchor, double height) => anchor switch
    {
        WtHud.Customization.HudAnchor.TopLeft or WtHud.Customization.HudAnchor.TopCenter or WtHud.Customization.HudAnchor.TopRight => 0,
        WtHud.Customization.HudAnchor.MiddleLeft or WtHud.Customization.HudAnchor.Center or WtHud.Customization.HudAnchor.MiddleRight => height / 2.0,
        _ => height,
    };

    private readonly record struct ModuleDrawContext(
        TelemetrySnapshot Snapshot,
        AttitudeSolution Ladder,
        AttitudeSolution Horizon,
        AttitudeSolution Bank,
        double Cx, double Cy, double CyLadder,
        double PxDeg, double Line, double Font, double FontSmall,
        double AttAlpha, double LadderStep, double Width, double Height);

    private void DrawModule(string moduleId, List<HudPrim> prims, ModuleDrawContext c)
    {
        switch (moduleId)
        {
            case "pitchLadder" when _opt.ShowPitchLadder && c.AttAlpha > 0.05 && !_opt.UseEngineAttitude:
                AddPitchLadder(prims, c.Ladder, c.Cx, c.CyLadder, c.PxDeg, c.Line, c.Font, c.AttAlpha, c.LadderStep);
                break;
            case "horizon" when _opt.ShowPitchLadder && _opt.ShowHorizon && c.AttAlpha > 0.05 && !_opt.UseEngineAttitude:
                AddHorizon(prims, c.Horizon, c.Cx, c.CyLadder, c.PxDeg, c.Line, c.AttAlpha);
                break;
            case "bankScale" when _opt.ShowBankScale && c.AttAlpha > 0.05 && !_opt.UseEngineBankScale:
                AddBankScale(prims, c.Bank, c.Cx, c.Cy, c.PxDeg, c.Line, c.FontSmall, c.AttAlpha);
                break;
            case "heading" when _opt.ShowHeadingTape && !_opt.UseEngineHeading:
                AddHeadingTape(prims, c.Snapshot, c.Cx, c.Cy, c.PxDeg, c.Line, c.Font, c.FontSmall);
                break;
            case "speedTape" when _opt.ShowSpeedTape && !_opt.UseEngineTapes:
                AddSpeedTape(prims, c.Snapshot, c.Cx, c.Cy, c.PxDeg, c.Line, c.Font, c.FontSmall);
                break;
            case "altTape" when _opt.ShowAltTape && !_opt.UseEngineTapes:
                AddAltTape(prims, c.Snapshot, c.Cx, c.Cy, c.PxDeg, c.Line, c.Font, c.FontSmall);
                break;
            case "fpm" when _opt.ShowFpm && !_opt.UseEngineFpm:
                AddFpm(prims, c.Snapshot, c.Cx, c.Cy, c.PxDeg, c.Line);
                break;
            case "dataBlock" when _opt.ShowDataBlock && !_opt.UseEngineData:
                AddDataBlock(prims, c.Snapshot, c.Cx, c.Cy, c.PxDeg, c.Font);
                break;
            case "navFriendly" when !_opt.UseEngineNavigation:
                AddNavFriendly(prims, c.Cx, c.Cy, c.PxDeg, c.Font, c.FontSmall);
                break;
            case "navEnemy":
                AddNavEnemy(prims, c.Cx, c.Cy, c.PxDeg, c.Font, c.FontSmall);
                break;
            case "navUnits" when !_opt.UseEngineNavigation:
                AddNavUnits(prims, c.Cx, c.Cy, c.PxDeg, c.FontSmall);
                break;
            case "edgeReturn" when !_opt.UseEngineNavigation:
                AddEdgeReturn(prims, c.Cx, c.Cy, c.PxDeg, c.Font);
                break;
            case "bottomAlerts" when !_opt.UseEngineStatus:
                AddGearFlaps(prims, c.Cx, c.Cy, c.PxDeg, c.Font);
                AddConfigDebug(prims, c.Cx, c.Cy, c.PxDeg, c.FontSmall);
                AddTerrainAlerts(prims, c.Cx, c.Cy, c.PxDeg, c.Font);
                AddNotice(prims, c.Cx, c.Cy, c.PxDeg, c.Font);
                break;
            case "speedAlerts" when !_opt.UseEngineAlerts:
                AddOverspeedAlert(prims, c.Cx, c.Cy, c.PxDeg, c.Font);
                AddStallAlert(prims, c.Cx, c.Cy, c.PxDeg, c.Font);
                break;
            default:
                AddCustomModule(prims, moduleId, c);
                break;
        }
    }

    public List<HudPrim> Build(TelemetrySnapshot s, AttitudeSolution att, int width, int height)
    {
        // DebugShowAll temporarily forces every display flag on. Keep that mutation
        // inside this call; otherwise disabling debug leaves hidden modules visible.
        var saved = (
            Pitch: _opt.ShowPitchLadder, Horizon: _opt.ShowHorizon,
            Bank: _opt.ShowBankScale, Speed: _opt.ShowSpeedTape,
            Alt: _opt.ShowAltTape, Heading: _opt.ShowHeadingTape,
            Fpm: _opt.ShowFpm, Data: _opt.ShowDataBlock,
            Source: _opt.ShowSourceLabel, Alerts: _opt.OnlyAlerts,
            ConfigBoxes: _opt.OnlyConfigBoxes, Formation: _opt.FormationOnly,
            BodyFixed: _opt.BodyFixedOnly);
        try
        {
            return BuildCore(s, att, width, height);
        }
        finally
        {
            _opt.ShowPitchLadder = saved.Pitch;
            _opt.ShowHorizon = saved.Horizon;
            _opt.ShowBankScale = saved.Bank;
            _opt.ShowSpeedTape = saved.Speed;
            _opt.ShowAltTape = saved.Alt;
            _opt.ShowHeadingTape = saved.Heading;
            _opt.ShowFpm = saved.Fpm;
            _opt.ShowDataBlock = saved.Data;
            _opt.ShowSourceLabel = saved.Source;
            _opt.OnlyAlerts = saved.Alerts;
            _opt.OnlyConfigBoxes = saved.ConfigBoxes;
            _opt.FormationOnly = saved.Formation;
            _opt.BodyFixedOnly = saved.BodyFixed;
        }
    }

    private List<HudPrim> BuildCore(TelemetrySnapshot s, AttitudeSolution att, int width, int height)
    {
        var prims = new List<HudPrim>();
        if (_opt.DebugShowAll)
        {
            _opt.ShowPitchLadder = true;
            _opt.ShowHorizon = true;
            _opt.ShowBankScale = true;
            _opt.ShowSpeedTape = true;
            _opt.ShowAltTape = true;
            _opt.ShowHeadingTape = true;
            _opt.ShowFpm = true;
            _opt.ShowDataBlock = true;
            _opt.ShowSourceLabel = true;
            _opt.OnlyAlerts = false;
            _opt.OnlyConfigBoxes = false;
            _opt.FormationOnly = false;
            _opt.BodyFixedOnly = false;
        }
        double pxDeg = _cal.EffectivePxPerDeg(height);
        double cx = width / 2.0 + _cal.CenterOffsetX;
        double cy = height / 2.0 + _cal.CenterOffsetY - _cal.LayoutOffsetYDeg * pxDeg;

        double blend = SmoothStep(Math.Clamp(_opt.ZoomBlend, 0, 1));
        _blend = blend;
        // 位置偏移只作用普通模式：瞄准模式（blend→1）下平滑归零，块回到瞄准布局默认位置，
        // 不叠加用户自定义偏移（否则会和瞄准布局的外推叠加飘出屏幕）。
        // 字号缩放不归零（只变大不位移）；俯仰梯偏移维持「叠加瞄准布局」的旧决策，不在这里处理。
        _tapeOffsetDeg = TapeOffsetDeg + (ModuleParam("speedTape", "aimOffsetDeg", 0.0) - TapeOffsetDeg) * blend;
        double speedOffset = ModuleParam("speedTape", "offsetDeg", TapeOffsetDeg);
        double speedAimOffset = ModuleParam("speedTape", "aimOffsetDeg", 0.0);
        _speedOffsetDeg = speedOffset + (speedAimOffset - speedOffset) * blend;
        double altOffset = ModuleParam("altTape", "offsetDeg", TapeOffsetDeg);
        double altAimOffset = ModuleParam("altTape", "aimOffsetDeg", 0.0);
        _altOffsetDeg = altOffset + (altAimOffset - altOffset) * blend;
        double headingOffset = ModuleParam("heading", "offsetDeg", HeadingOffsetDeg);
        double headingAimOffset = ModuleParam("heading", "aimOffsetDeg", 0.0);
        _headingOffsetDeg = headingOffset + (headingAimOffset - headingOffset) * blend;
        double ladderAimDrop = ModuleParam("pitchLadder", "aimDropDeg", 0.0);
        _ladderCenterOffsetPx = ladderAimDrop * pxDeg * blend
                                + _opt.LadderOffsetYDeg * pxDeg;
        double bankRadius = ModuleParam("bankScale", "radiusDeg", BankRadiusDeg);
        double bankAimRadius = ModuleParam("bankScale", "aimRadiusDeg", 0.0);
        _bankRadiusDeg = bankRadius + (bankAimRadius - bankRadius) * blend;
        _bankCenterUpPx = ModuleParam("bankScale", "aimCenterUpDeg", 0.0) * pxDeg * blend;
        double cyLadder = cy + _ladderCenterOffsetPx;
        double ladderStep = Math.Max(1.0, ModuleParam("pitchLadder", "rungStepDeg", 5.0));

        double line = Math.Max(1.0, 0.050 * pxDeg);
        double font = 0.72 * pxDeg;
        double fontSmall = 0.55 * pxDeg;

        // 0.6 自定义层：按模块给显示列表打标，后处理层据此做显隐/位移/缩放。
        void Tag(string moduleId, Action draw)
        {
            int start = prims.Count;
            draw();
            for (int i = start; i < prims.Count; i++) prims[i].ModuleId = moduleId;
        }

        void TagLastText(string moduleId, string slotId, Action draw)
        {
            int start = prims.Count;
            Tag(moduleId, draw);
            for (int i = start; i < prims.Count; i++)
                if (prims[i].Kind == HudPrimKind.Text) prims[i].SlotId = slotId;
        }

        if (_opt.OnlyAlerts)
        {
            if (!_opt.UseEngineStatus)
            {
                TagLastText("bottomAlerts", "gearFlaps", () => AddGearFlaps(prims, cx, cy, pxDeg, font));
                TagLastText("bottomAlerts", "terrain", () => AddTerrainAlerts(prims, cx, cy, pxDeg, font));
                TagLastText("bottomAlerts", "notice", () => AddNotice(prims, cx, cy, pxDeg, font));
            }
            if (!_opt.UseEngineAlerts)
            {
                TagLastText("speedAlerts", "text", () => AddStallAlert(prims, cx, cy, pxDeg, font));
                TagLastText("speedAlerts", "text", () => AddOverspeedAlert(prims, cx, cy, pxDeg, font));
            }
            return prims;
        }

        if (_opt.OnlyConfigBoxes)
        {
            if (!_opt.UseEngineStatus)
                TagLastText("bottomAlerts", "gearFlaps", () => AddGearFlaps(prims, cx, cy, pxDeg, font));
            return prims;
        }

        if (_opt.FormationOnly)
        {
            // 编队模式：视野中心完全留给外部视觉，只保留编队信息 + 三个最小读数。
            // 航向带保留 —— 友机标记的方位是相对航向的，没有带就没有参照。
            // FPM 必须保留：引导圈的用法就是「把 FPM 横移进圈里」，藏了 FPM 这个动作无从谈起。
            // 布局微调：编队块整体上下偏移 + 字号缩放（航向带/FPM 不跟，它们有自己的布局项）。
            // 位置偏移两种模式都生效，字号缩放不乘。
            var lay = _opt.Layout;
            double fcy = cy + lay.FormationOffsetY * pxDeg;
            double ffont = font * lay.FormationScale;
            double ffontSmall = fontSmall * lay.FormationScale;
            if (_opt.ShowHeadingTape && !_opt.UseEngineHeading)
                Tag("heading", () => AddHeadingTape(prims, s, cx, cy, pxDeg, line, font, fontSmall));
            if (_opt.ShowFpm && !_opt.UseEngineFpm)
                Tag("fpm", () => AddFpm(prims, s, cx, cy, pxDeg, line));
            if (!_opt.UseEngineFormation)
                Tag("bottomAlerts", () => AddFormationAssist(prims, s, cx, fcy, pxDeg, line, ffontSmall));
            var engineWingman = _opt.UseEngineFormation
                && (_opt.Guide is not null || _opt.LeadStatusMain.Length > 0);
            if (engineWingman && _opt.Guide is { } wg) _opt.FormationTargetKmh = wg.CurrentKmh + wg.DeltaKmh;
            if (!engineWingman)
                Tag("bottomAlerts", () => AddFormationGuidance(prims, s, cx, fcy, pxDeg, ffont, ffontSmall));
            // Formation-only readout: skip the old tapes when the engine tape path owns them.
            if (!_opt.UseEngineTapes)
                Tag("bottomAlerts", () => AddFormationReadout(prims, s, cx, fcy, pxDeg, line, ffont, ffontSmall));
            TagLastText("bottomAlerts", "terrain", () => AddTerrainAlerts(prims, cx, cy, pxDeg, font));
            TagLastText("speedAlerts", "text", () => AddOverspeedAlert(prims, cx, cy, pxDeg, font));
            TagLastText("speedAlerts", "text", () => AddStallAlert(prims, cx, cy, pxDeg, font));
            TagLastText("bottomAlerts", "notice", () => AddNotice(prims, cx, cy, pxDeg, font));
            AddSplash(prims, cx, cy, pxDeg, font, line);
            return prims;
        }

        double attAlpha = att.Source == AttitudeSource.Unavailable ? 0.0 : Math.Clamp(att.Confidence, 0, 1);
        if (_opt.BodyFixedOnly) attAlpha = 0.0;
        if (_opt.DebugShowAll)
        {
            attAlpha = 1.0;
            blend = 0.0;
            _blend = 0.0;
        }

        var attLadder = ApplyAnimatedSource(att, "pitchLadder", bank: false);
        var attHorizon = ApplyAnimatedSource(att, "horizon", bank: false);
        var attBank = ApplyAnimatedSource(att, "bankScale", bank: true);
        var drawContext = new ModuleDrawContext(
            s, attLadder, attHorizon, attBank, cx, cy, cyLadder,
            pxDeg, line, font, fontSmall, attAlpha, ladderStep, width, height);
        var layout = Customization?.EffectiveLayout;
        if (layout is not null)
        {
            foreach (var module in layout.Modules.Values
                         .Where(m => m.Kind == WtHud.Customization.HudModuleKind.Custom
                             || WtHud.Customization.HudAnimationModuleRegistry.DefaultDrawOrder.ContainsKey(m.Id))
                         .OrderBy(m => m.Order != 0 ? m.Order
                             : (WtHud.Customization.HudAnimationModuleRegistry.DefaultDrawOrder.TryGetValue(m.Id, out var order) ? order : 1000))
                         .ThenBy(m => m.Id, StringComparer.Ordinal))
            {
                if (!module.Enabled) continue;
                var id = module.Id;
                Tag(id, () => DrawModule(id, prims, drawContext));
            }
        }
        else
        {
            foreach (var id in WtHud.Customization.HudAnimationModuleRegistry.DefaultDrawOrder
                         .OrderBy(p => p.Value).Select(p => p.Key))
                Tag(id, () => DrawModule(id, prims, drawContext));
        }
        if (_opt.FormationAssist && !_opt.UseEngineFormation)
            Tag("bottomAlerts", () => AddFormationAssist(prims, s, cx, cy, pxDeg, line, fontSmall));
        if (_opt.ShowSourceLabel)
            Tag("sourceLabel", () => AddSourceLabel(prims, att, cx, cy, pxDeg, font));

        AddSplash(prims, cx, cy, pxDeg, font, line);

        return prims;
    }

    /// <summary>
    /// SPLASH：自己击落敌机时的播报（中文「击落」/ 英文 SPLASH），实心绿底 + 目标名。
    /// 位于中心上方；无动画，由渲染循环直接开关。
    /// </summary>
    private void AddSplash(List<HudPrim> prims, double cx, double cy, double pxDeg, double font, double line)
    {
        if (string.IsNullOrEmpty(_opt.SplashMain) || _opt.SplashAlpha <= 0.02) return;
        double alpha = Math.Clamp(_opt.SplashAlpha, 0, 1);
        double big = font * 2.6;
        double y = cy - 6.0 * pxDeg;                     // 屏幕中心上方，正对俯仰梯中部

        // 中文「击落」：两个字按固定字距排、框宽按内容收紧。
        // 直接用一段文本居中会「只有中间有字」或「分得太开」，两种都难看。
        string main = _opt.SplashMain;
        bool cjkPair = main.Length == 2 && main[0] >= 0x2E80 && main[1] >= 0x2E80;
        double glyphW = big;
        double charGap = big * 0.28;
        double textW = cjkPair ? glyphW * 2 + charGap : TextWidthEm(main) * big;
        double w = Math.Max(big * 2.0, textW + big * 0.55);
        double h = big * 1.10;                           // 扁一点，别顶到上下
        double left = cx - w / 2;
        double top = y - h / 2;

        // 实心绿底：HudPrim 的 Polyline 只描边，用横线扫描填充（无动画，直接出现/消失）
        var fill = Fade(_opt.Color, alpha * 0.92);
        const int rows = 18;
        double rh = h / rows;
        for (int i = 0; i < rows; i++)
        {
            double ly = top + rh * (i + 0.5);
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = rh + 0.6, Color = fill,
                Points = { (left, ly), (left + w, ly) },
            });
        }
        if (cjkPair)
        {
            double dx = (glyphW + charGap) / 2;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = main[0].ToString(), Align = HudAlign.Center, FontSize = big,
                Color = Fade(new HudColor(2, 20, 10, 255), alpha), Points = { (cx - dx, y) },
            });
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = main[1].ToString(), Align = HudAlign.Center, FontSize = big,
                Color = Fade(new HudColor(2, 20, 10, 255), alpha), Points = { (cx + dx, y) },
            });
        }
        else
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = main, Align = HudAlign.Center, FontSize = big,
                Color = Fade(new HudColor(2, 20, 10, 255), alpha), Points = { (cx, y) },
            });
        }

        // 被击落目标名：无框，普通绿字，放在框下面一点
        if (!string.IsNullOrEmpty(_opt.SplashSub))
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = _opt.SplashSub, Align = HudAlign.Center,
                FontSize = font * 1.15, Color = Fade(_opt.Color, alpha * 0.95),
                Points = { (cx, y + h / 2 + font * 1.35) },
            });
        }
    }

    // ---------------------------------------------------------------- attitude

    /// <summary>把动画模块的 source/gain/offset 叠到姿态上；只改该模块的副本，不污染其它模块。</summary>
    private AttitudeSolution ApplyAnimatedSource(AttitudeSolution att, string moduleId, bool bank)
    {
        var set = Customization;
        var ctx = CustomContext;
        if (set?.EffectiveLayout is null || ctx is null
            || !set.EffectiveLayout.Modules.TryGetValue(moduleId, out var module))
            return att;

        double Read(string slot, double fallback)
        {
            if (!module.Slots.TryGetValue(slot, out var def)
                || string.IsNullOrWhiteSpace(def.Expression)) return fallback;
            try { return WtHud.Customization.HudExpression.CompileCached(def.Expression, ctx.Variables?.Keys).Evaluate(ctx).AsNumber(); }
            catch (WtHud.Customization.HudExpressionException) { return fallback; }
        }

        // Default layouts use the literal expressions "pitch"/"bank" as their source.
        // Those literals must mean the *corrected* AttitudeSolution, not the raw
        // TelemetrySnapshot value: pitch sign, pitch zero, bank sign and bank trim are
        // already applied to att. Reading the raw field here silently bypassed them
        // (pitch sign changed the data but the ladder still used the old raw pitch).
        var sourceExpression = module.Slots.TryGetValue("source", out var sourceSlot)
            ? sourceSlot.Expression?.Trim()
            : null;
        // Only the pitch default is migrated to the corrected attitude here. The bank
        // default remains the raw snapshot value for compatibility: otherwise bankSign
        // and bankTrim retroactively invert every existing layout's roll display.
        var useCorrectedPitch = !bank
            && string.Equals(sourceExpression, "pitch", StringComparison.OrdinalIgnoreCase);
        var source = useCorrectedPitch
            ? att.PitchDeg
            : Read("source", bank ? att.BankDeg : att.PitchDeg);
        var gain = Read("gain", 1.0);
        var offset = Read("offset", 0.0);
        var value = source * gain + offset;
        return bank
            ? new AttitudeSolution { PitchDeg = att.PitchDeg, BankDeg = value, Source = att.Source, Confidence = att.Confidence }
            : new AttitudeSolution { PitchDeg = value, BankDeg = att.BankDeg, Source = att.Source, Confidence = att.Confidence };
    }

    private void AddPitchLadder(List<HudPrim> prims, AttitudeSolution att, double cx, double cy,
        double pxDeg, double line, double font, double alpha, double stepDeg)
    {
        double theta = -att.BankDeg * _cal.RollCoupling * Deg2Rad;
        double cos = Math.Cos(theta), sin = Math.Sin(theta);
        var col = Fade(_opt.Color, alpha);
        double bracketScale = Math.Max(0.05, ModuleParam("pitchLadder", "bracketScale", 1.0));
        double gapScale = Math.Max(0.05, ModuleParam("pitchLadder", "gapScale", 1.0));
        double labelGapScale = Math.Max(0.05, ModuleParam("pitchLadder", "labelGapScale", 1.0));
        double hookScale = Math.Max(0.05, ModuleParam("pitchLadder", "hookScale", 1.0));
        double labelFont = font * Math.Max(0.2, ModuleParam("pitchLadder", "labelFontScale", 1.0));
        double maxRung = Math.Max(1, ModuleParam("pitchLadder", "maxRungDeg", 90));
        double rungClip = Math.Max(1, ModuleParam("pitchLadder", "rungClipDeg", 7.0));
        double gap = LadderGapDeg * pxDeg * gapScale;
        double hook = LadderHookDeg * pxDeg * hookScale;
        double labelGap = LadderLabelGapDeg * pxDeg * labelGapScale;

        for (double p = -90; p <= 90; p += stepDeg)
        {
            if (p == 0) continue;
            if (Math.Abs(p) > maxRung + 0.001) continue;
            double dy = (att.PitchDeg - p) * pxDeg;
            if (Math.Abs(dy) > rungClip * pxDeg) continue;

            double half = (Math.Abs(p) <= 10 ? LadderWideHalfDeg : LadderNarrowHalfDeg) * pxDeg * bracketScale;
            bool dashed = p < 0;
            AddRotatedSegment(prims, cx, cy, -half, dy, -gap, dy, cos, sin, line, col, dashed);
            AddRotatedSegment(prims, cx, cy, gap, dy, half, dy, cos, sin, line, col, dashed);

            // hook ticks at both ends pointing toward the horizon (classic HUD ladder shape)
            double tickDir = p > 0 ? 1 : -1;
            AddRotatedSegment(prims, cx, cy, half, dy, half, dy + tickDir * hook, cos, sin, line, col, dashed);
            AddRotatedSegment(prims, cx, cy, -half, dy, -half, dy + tickDir * hook, cos, sin, line, col, dashed);

            double lx = half + labelGap;
            AddRotatedText(prims, cx, cy, lx, dy, p.ToString("0.#"), labelFont, HudAlign.Left, cos, sin, Fade(_opt.Color, alpha * 0.95));
            AddRotatedText(prims, cx, cy, -lx, dy, p.ToString("0.#"), labelFont, HudAlign.Right, cos, sin, Fade(_opt.Color, alpha * 0.95));
        }

        // 机头基准短线：固定在俯仰梯锚点高度、不随坡度旋转。梯子移动时，这两段线对准的刻度
        // 就是机头当前指向的俯仰值；内端与地平线半宽相同，平飞时与地平线连成一条长横线。
        double refW = line * 1.7;
        var refCol = Fade(_opt.Color, alpha * 0.95);
        AddSegment(prims, cx - NoseRefOuterDeg * pxDeg, cy, cx - NoseRefInnerDeg * pxDeg, cy, refW, refCol);
        AddSegment(prims, cx + NoseRefInnerDeg * pxDeg, cy, cx + NoseRefOuterDeg * pxDeg, cy, refW, refCol);
    }

    /// <summary>地平线：加粗加长到与机头基准短线内端相接，平飞时读作一条贯穿的长横线。</summary>
    private void AddHorizon(List<HudPrim> prims, AttitudeSolution att, double cx, double cy, double pxDeg, double line, double alpha)
    {
        double theta = -att.BankDeg * _cal.RollCoupling * Deg2Rad;
        double cos = Math.Cos(theta), sin = Math.Sin(theta);
        double dy = att.PitchDeg * pxDeg;
        double half = NoseRefInnerDeg * pxDeg;      // 与机头基准短线内端对齐
        double gap = HorizonGapDeg * pxDeg;
        var col = Fade(_opt.Color, alpha);
        double wide = line * 2.0;                   // 比普通梯线粗一倍：地平线要醒目
        AddRotatedSegment(prims, cx, cy, -half, dy, -gap, dy, cos, sin, wide, col, false);
        AddRotatedSegment(prims, cx, cy, gap, dy, half, dy, cos, sin, wide, col, false);
    }

    private void AddBankScale(List<HudPrim> prims, AttitudeSolution att, double cx, double cyIn, double pxDeg,
        double line, double font, double alpha)
    {
        // In the aiming layout the scale grows to ~2x and lifts, so it hugs the top of the
        // screen instead of sitting near the boresight.
        double cy = cyIn - _bankCenterUpPx;
        double r = _bankRadiusDeg * pxDeg;
        double tickSpan = Math.Max(1, ModuleParam("bankScale", "tickSpanDeg", 60.0));
        double tickEvery = Math.Max(1, ModuleParam("bankScale", "tickEveryDeg", 10.0));
        double labelEvery = Math.Max(tickEvery, ModuleParam("bankScale", "labelEveryDeg", 30.0));
        double tickLenScale = Math.Max(0.05, ModuleParam("bankScale", "tickLenScale", 1.0));
        double labelGapDeg = Math.Max(0, ModuleParam("bankScale", "labelGapDeg", 1.2));
        double labelFont = font * Math.Max(0.2, ModuleParam("bankScale", "labelFontScale", 1.0));
        double showPointer = ModuleParam("bankScale", "showPointer", 1.0);
        double showReadout = ModuleParam("bankScale", "showReadout", 1.0);
        // Rotating roll scale: the ticks/labels turn with the aircraft while a fixed index
        // (e.g. a W/waterline glyph at the top) marks the current bank.
        double rotateWithBank = ModuleParam("bankScale", "rotateWithBank", 0.0);
        double linear = ModuleParam("bankScale", "linear", 0.0);
        double horizontalScale = Math.Max(0.05, ModuleParam("bankScale", "horizontalScale", 1.0));
        double scaleRotation = rotateWithBank > 0.5 ? att.BankDeg : 0.0;
        // When the scale rotates, keep the pointer fixed at the top as the index.
        double pointerAngle = rotateWithBank > 0.5
            ? 0.0
            : Math.Clamp(att.BankDeg, -tickSpan, tickSpan);

        if (linear > 0.5)
        {
            // Linear roll scale: a horizontal bar of ticks/labels that slides with bank.
            // Useful with a fixed index glyph (e.g. a W/waterline) below it.
            for (double a = -tickSpan; a <= tickSpan + 1e-9; a += tickEvery)
            {
                double x = cx + (a - scaleRotation) * pxDeg * horizontalScale;
                bool labeled = Math.Abs(a % labelEvery) < 0.01;
                bool major = a == 0 || labeled;
                double len = (major ? 1.15 : 0.70) * pxDeg * tickLenScale;
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Line,
                    Width = line,
                    Color = Fade(_opt.Color, alpha * (major ? 1.0 : 0.65)),
                    Points = { (x, cy - len / 2), (x, cy + len / 2) },
                });
                if (labeled && Math.Abs(a) > 0.001)
                {
                    prims.Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text,
                        Text = Math.Abs(a).ToString("0"),
                        Align = HudAlign.Center,
                        FontSize = labelFont,
                        Color = Fade(_opt.Color, alpha * 0.8),
                        Points = { (x, cy) },
                    });
                }
            }
            if (showPointer > 0.5)
            {
                double tri = 0.8 * pxDeg;
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Polyline,
                    Width = line,
                    Color = Fade(_opt.WarnColor, alpha),
                    Points =
                    {
                        (cx, cy + tri * 1.6),
                        (cx - tri, cy + tri * 0.4),
                        (cx + tri, cy + tri * 0.4),
                        (cx, cy + tri * 1.6),
                    },
                });
                if (showReadout > 0.5)
                {
                    prims.Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text,
                        Text = Math.Round(Math.Abs(att.BankDeg)).ToString("0"),
                        Align = HudAlign.Center,
                        FontSize = font * 0.78,
                        Color = Fade(_opt.WarnColor, alpha),
                        Points = { (cx, cy + tri * 2.8) },
                    });
                }
            }
            return;
        }

        for (double a = -tickSpan; a <= tickSpan + 1e-9; a += tickEvery)
        {
            double ang = (-90 + a - scaleRotation) * Deg2Rad;
            bool labeled = Math.Abs(a % labelEvery) < 0.01;
            bool major = a == 0 || labeled;
            double len = (major ? 1.0 : 0.55) * pxDeg * tickLenScale;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line,
                Width = line,
                Color = Fade(_opt.Color, alpha * (major ? 1.0 : 0.65)),
                Points =
                {
                    (cx + Math.Cos(ang) * r, cy + Math.Sin(ang) * r),
                    (cx + Math.Cos(ang) * (r + len), cy + Math.Sin(ang) * (r + len)),
                },
            });
            if (labeled && Math.Abs(a) > 0.001)
            {
                double tr = r + len + labelGapDeg * pxDeg;
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text,
                    Text = Math.Abs(a).ToString("0"),
                    Align = HudAlign.Center,
                    FontSize = labelFont,
                    Color = Fade(_opt.Color, alpha * 0.8),
                    Points = { (cx + Math.Cos(ang) * tr, cy + Math.Sin(ang) * tr) },
                });
            }
        }

        if (showPointer <= 0.5) return;

        // current bank pointer
        double pa = (-90 + pointerAngle) * Deg2Rad;
        double tipR = r - 1.6 * pxDeg;
        double baseR = r - 3.9 * pxDeg;
        double hw = 0.9 * pxDeg;
        double tx = cx + Math.Cos(pa) * tipR, ty = cy + Math.Sin(pa) * tipR;
        double bx = cx + Math.Cos(pa) * baseR, by = cy + Math.Sin(pa) * baseR;
        double px = -Math.Sin(pa) * hw, py = Math.Cos(pa) * hw;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Polyline,
            Width = line,
            Color = Fade(_opt.WarnColor, alpha),
            Points = { (tx, ty), (bx + px, by + py), (bx - px, by - py), (tx, ty) },
        });

        if (showReadout <= 0.5) return;

        // Bank pointer interior: full roll magnitude on top, upright/inverted sign underneath.
        // "+" = belly down (normal), "-" = belly up (inverted).
        string bankText = Math.Round(Math.Abs(att.BankDeg)).ToString("0");
        string bankSign = att.BankDeg >= 0 ? "+" : "-";
        double midR = (tipR + baseR) / 2.0 + 0.25 * pxDeg;   // slightly toward the tip
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text,
            Text = bankText,
            Align = HudAlign.Center,
            FontSize = font * 0.78,
            Color = Fade(_opt.WarnColor, alpha),
            Points = { (cx + Math.Cos(pa) * midR, cy + Math.Sin(pa) * midR) },
        });
        double signR = midR - 0.95 * pxDeg;   // toward the base = "below" the number
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text,
            Text = bankSign,
            Align = HudAlign.Center,
            FontSize = font * 1.05,           // deliberately bigger: it is the upright/inverted flag
            Color = Fade(_opt.WarnColor, alpha),
            Points = { (cx + Math.Cos(pa) * signR, cy + Math.Sin(pa) * signR) },
        });
    }

    // ---- 编队辅助：友机标记的横向分层（lane）----

    /// <summary>最多同时画几个友机标记（沿用原来的显示上限，不改数据来源）。</summary>
    private const int FormationMarkCap = 4;

    /// <summary>横向防重叠最多分几行。友机显示上限 4 架，4 行足够。</summary>
    private const int FormationMaxLanes = 4;

    /// <summary>
    /// 每层的纵向行距（度）。一层 = 「三角形/箭头 + 距离字」整组。
    /// <para>★ 为什么不是更小的 1.35：整组从三角形顶点（带上方 1.0°）到距离字顶边
    /// （中心 2.4° + 半字高 ≈ 2.675°）约 1.7° 高。行距小于整组高度时，上一行的三角形
    /// 会压进下一行的距离字里 —— 实测 1.35 仍重叠约 8 px，1.75 只差 2 px 且三角形紧贴
    /// 下一行文字（看起来像在给下面那行编号）。2.6 让三角形离自己的距离字更近，读起来不串行。
    /// 代价：45° FOV 下上方只放得下 3 行，第 4 架挤不进来时按「超界就少画」丢弃；
    /// FOV 更大或编队块下移时仍能放满 4 行（上限由 <see cref="MaxLanesFittingAboveTape"/> 决定）。</para>
    /// </summary>
    private const double FormationLaneStepDeg = 2.6;

    /// <summary>距离字中心到航向带的垂直距离（度），和三角形底边留出视觉间隙。</summary>
    private const double FormationRangeTextDeg = 2.4;

    /// <summary>
    /// 一个友机标记的绘制参数（排序 + 分层用的中间结果）。
    /// <para><see cref="DisplayX"/> 是三角/箭头的锚点 x；<see cref="CenterX"/> + <see cref="HalfWidthPx"/>
    /// 是整块标记（图形 + 距离字）在横向上的占位区间 —— 带内标记居中，带外标记的箭头钉在带边缘、
    /// 距离字向带内排，所以占位区间的中心不等于锚点。</para>
    /// </summary>
    private readonly record struct FormationMark(
        double RelBearingDeg, double DisplayX, double CenterX, double HalfWidthPx,
        bool OnTape, string RangeText, int SourceIndex);

    /// <summary>
    /// 给一组横向可能重叠的标记分配行（lane）。输入必须按显示 x 升序（调用方按相对方位排好）；
    /// 每个标记带自己的估算半宽，贪心取第一个与已放标记不重叠的行。
    /// <para>返回每个标记的行号；-1 = 行数不够，调用方应少画这个标记（不叠字、不出屏）。</para>
    /// <para>纯逻辑、不碰渲染，所以自检可以直接断言「两个接近方位必落在不同行」。</para>
    /// </summary>
    internal static int[] AssignFormationLanes(IReadOnlyList<double> centerX, IReadOnlyList<double> halfWidthPx,
                                               int maxLanes)
    {
        int n = centerX.Count;
        var lanes = new int[n];
        if (n == 0) return lanes;
        if (maxLanes <= 0 || halfWidthPx.Count != n)
        {
            for (int i = 0; i < n; i++) lanes[i] = -1;
            return lanes;
        }

        // 每行记已放标记的最右边缘。x 升序下，后放的标记只要和最右边缘比 ——
        // 能放进这一行，说明它和这一行里所有更靠左的标记都不相交。
        var laneRightEdge = new double[maxLanes];
        var laneUsed = new bool[maxLanes];
        for (int i = 0; i < n; i++)
        {
            double left = centerX[i] - halfWidthPx[i];
            int lane = -1;
            for (int k = 0; k < maxLanes; k++)
            {
                if (laneUsed[k] && left < laneRightEdge[k]) continue;   // 和这一行撞了
                lane = k;
                laneUsed[k] = true;
                laneRightEdge[k] = centerX[i] + halfWidthPx[i];
                break;
            }
            lanes[i] = lane;
        }
        return lanes;
    }

    /// <summary>
    /// 航向带上方还能放几行（含基准行）。距离字的顶边不能跑出屏幕（含 2~4 px 安全边，
    /// 避免贴边被裁），按 <see cref="FormationLaneStepDeg"/> 一档往下数。
    /// <para>基准行永远保留：航向带本身被布局微调顶到屏幕上方时按旧行为被裁掉，不在这里额外隐藏。</para>
    /// </summary>
    private static int MaxLanesFittingAboveTape(double tapeY, double pxDeg, double fontSmall)
    {
        double textHalfPx = 0.5 * fontSmall + 1.0;
        double topMarginPx = Math.Max(1.5, 0.15 * pxDeg);
        double baseTextTopPx = tapeY - FormationRangeTextDeg * pxDeg - textHalfPx;
        if (baseTextTopPx < topMarginPx) return 1;
        int lanes = 1 + (int)((baseTextTopPx - topMarginPx) / (FormationLaneStepDeg * pxDeg));
        return Math.Clamp(lanes, 1, FormationMaxLanes);
    }

    /// <summary>
    /// 编队辅助：友机三角标在航向带**上方**（标在带上会和刻度数字打架）。
    /// 超出航向带可见范围（±25°）就退化成端头指向箭头，提示往哪边转能看到他。
    /// 这里没有高度差：map_obj 不含 z 坐标，单机拿不到，只能等数据链。
    /// <para>★ 为什么分层：友机相对方位接近时，x 只差几个像素，三角形和距离字会直接叠成一团
    /// （issue #2）。所以按方位排序后，若和已放好的标记横向重叠，就把这个标记整体抬到上一行；
    /// 三角形/箭头和距离字同层移动、保持垂直对齐，颜色不变。</para>
    /// </summary>
    private void AddFormationAssist(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy,
                                    double pxDeg, double line, double fontSmall)
    {
        if (_opt.Friendlies.Count == 0) return;

        double y = cy - _headingOffsetDeg * pxDeg;
        double span = HeadingHalfSpanDeg * pxDeg;
        double pxPerDeg = 0.24 * pxDeg;          // 与 AddHeadingTape 的刻度比例必须一致
        var col = _opt.FriendlyColor;

        // 1) 收集本帧要画的标记。数量和来源沿用原规则（Friendlies 前 4 个），只做方位归一化。
        int n = Math.Min(_opt.Friendlies.Count, FormationMarkCap);
        var marks = new FormationMark[n];
        for (int i = 0; i < n; i++)
        {
            var f = _opt.Friendlies[i];
            double d = f.RelBearingDeg;
            while (d > 180) d -= 360;
            while (d < -180) d += 360;

            double rawX = cx + d * pxPerDeg;
            bool onTape = Math.Abs(rawX - cx) <= span;
            // 带外标记的 x 钉在带边缘：同侧多架友机的 x 完全一样，比带内更容易叠，同样走分层。
            double dir = d > 0 ? 1.0 : -1.0;
            double x = onTape ? rawX : cx + dir * span;
            string text = FormatRange(f.RangeM);
            // 估算标记横向占位：三角形底边 1.1° 宽；距离字按 HUD 字体 0.62 em/字符估。
            // 带内标记图形/文字都居中；带外标记的距离字从带边缘向带内排（右对齐还留 0.75° 间距），
            // 所以整块的中心要往带内挪，否则「带边缘箭头」和旁边的带内标记会漏判重叠。
            double textWidthPx = TextWidthEm(text) * fontSmall;
            double centerX, halfWidthPx;
            if (onTape)
            {
                centerX = x;
                halfWidthPx = Math.Max(1.1 * pxDeg, textWidthPx) / 2.0;
            }
            else
            {
                double innerOffsetPx = 0.75 * pxDeg + textWidthPx;
                centerX = x - dir * innerOffsetPx / 2.0;
                halfWidthPx = innerOffsetPx / 2.0;
            }
            marks[i] = new FormationMark(d, x, centerX, halfWidthPx, onTape, text, i);
        }

        // 2) 横向防重叠：按标记占位中心（≈ 相对方位；带内单调）排序后贪心分行。
        //    同方位时按原顺序稳定排，避免同帧内顺序抖动。
        Array.Sort(marks, (a, b) =>
        {
            int byCenter = a.CenterX.CompareTo(b.CenterX);
            if (byCenter != 0) return byCenter;
            int byBearing = a.RelBearingDeg.CompareTo(b.RelBearingDeg);
            return byBearing != 0 ? byBearing : a.SourceIndex.CompareTo(b.SourceIndex);
        });
        var centers = new double[n];
        var halfWidths = new double[n];
        for (int i = 0; i < n; i++)
        {
            centers[i] = marks[i].CenterX;
            halfWidths[i] = marks[i].HalfWidthPx;
        }
        int maxLanes = Math.Min(FormationMaxLanes, MaxLanesFittingAboveTape(y, pxDeg, fontSmall));
        int[] lanes = AssignFormationLanes(centers, halfWidths, maxLanes);

        // 3) 画：同一标记的三角/箭头与距离字共用 lane 的纵向偏移（-y = 屏幕上更靠上）。
        for (int i = 0; i < n; i++)
        {
            int lane = lanes[i];
            if (lane < 0) continue;      // 上方放不下新的一行：少画一个，也不叠字/不出屏
            var m = marks[i];
            double x = m.DisplayX;
            double laneY = y - lane * FormationLaneStepDeg * pxDeg;
            double textY = laneY - FormationRangeTextDeg * pxDeg;

            if (m.OnTape)
            {
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Polyline, Width = line, Color = col,
                    Points =
                    {
                        (x, laneY - 1.0 * pxDeg), (x - 0.55 * pxDeg, laneY - 1.65 * pxDeg),
                        (x + 0.55 * pxDeg, laneY - 1.65 * pxDeg), (x, laneY - 1.0 * pxDeg),
                    },
                });
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = m.RangeText, Align = HudAlign.Center,
                    FontSize = fontSmall, Color = col, Points = { (x, textY) },
                });
            }
            else
            {
                double dir = m.RelBearingDeg > 0 ? 1.0 : -1.0;
                double ex = x;           // 已经在带边缘
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Polyline, Width = line, Color = col,
                    Points =
                    {
                        (ex - dir * 0.5 * pxDeg, laneY - 1.6 * pxDeg), (ex, laneY - 1.05 * pxDeg),
                        (ex - dir * 0.5 * pxDeg, laneY - 0.5 * pxDeg),
                    },
                });
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = m.RangeText,
                    Align = dir > 0 ? HudAlign.Right : HudAlign.Left,
                    FontSize = fontSmall, Color = col,
                    Points = { (ex - dir * 0.75 * pxDeg, textY) },
                });
            }
        }
    }

    /// <summary>编队看的是百米级间距，所以 1 km 以内直接显示米（取整到 10 m）。</summary>
    private string FormatRange(double metres) => Units.DistanceLong(metres, _opt.LengthUnit);

    /// <summary>同上，但带单位。距离行和「远距例外」行共用，避免两处取整规则漂移。</summary>
    private string FormatRangeShort(double metres) => Units.DistanceShort(metres, _opt.LengthUnit);

    /// <summary>
    /// 编队模式的三个最小读数：速度 / 高度 / 航向，放在画面下方，避开视野中心。
    /// 数值在上、单位在下，两行一组。
    /// </summary>
    /// <summary>
    /// 编队引导：准星正下方，三行，按"先方向、再距离、最后动作"排。
    /// <para>编队时眼睛大部分时间在窗外，扫一眼就要能照做，所以方向用最大字号，
    /// 距离/接近率用辅助字号，加减速只在需要时出现（平时不占视觉）。</para>
    /// </summary>
    private void AddFormationGuidance(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy,
                                      double pxDeg, double font, double fontSmall)
    {
        // 长机模式：只报状态，不给任何数字。位置和僚机模式的主行对齐，切换角色时视线不用移。
        if (_opt.LeadStatusMain.Length > 0)
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = _opt.LeadStatusMain, Align = HudAlign.Center,
                FontSize = font * 1.45, Color = _opt.LeadStatusWarn ? _opt.WarnColor : _opt.Color,
                Points = { (cx, cy + 7.4 * pxDeg) },
            });

            if (_opt.LeadStatusSub.Length > 0)
            {
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = _opt.LeadStatusSub, Align = HudAlign.Center,
                    FontSize = fontSmall * 1.3, Color = _opt.WarnColor,
                    Points = { (cx, cy + 8.7 * pxDeg) },
                });
            }

            // 僚机表：贴在速度带右侧、状态行下方。
            // ★ 不设行数上限：具名队形三槽位，但四人以上、外加「数据错误」行时截断会静默少报。
            //   超出屏幕的部分由渲染目标自然裁掉（Screen 上根本画不到那里）。
            if (_opt.LeadWingRows.Count > 0)
            {
                // 从主状态下方起：8.0° 是「大字下沿（8.2）- 半行」，再往下三行到 10.4°，
                // 仍在速度条那一行的左边，不会压上去。
                double rowY = cy + 8.0 * pxDeg;
                double labelX = cx - 10.6 * pxDeg;
                double stateX = cx - 10.2 * pxDeg;
                foreach (var row in _opt.LeadWingRows)
                {
                    prims.Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text, Text = row.Label, Align = HudAlign.Right,
                        FontSize = fontSmall * 0.95, Color = Fade(_opt.Color, 0.85),
                        Points = { (labelX, rowY) },
                    });
                    prims.Add(new HudPrim
                    {
                        Kind = HudPrimKind.Text, Text = row.State, Align = HudAlign.Left,
                        // 到位用绿色，掉队/冲出/偏离用琥珀：一眼分出「谁不用管」
                        FontSize = fontSmall * 0.95,
                        Color = row.Warn ? _opt.WarnColor : Fade(_opt.Color, 0.9),
                        Points = { (stateX, rowY) },
                    });
                    rowY += 1.2 * pxDeg;
                }
            }

            // 长机也画速度条：一句 ADD POWER 说不清「差多少、到哪停」，
            // 目标就是设定马赫换算出的真空速，和僚机用同一套尺。
            if (_opt.LeadSpeedBar is (double curKmh, double tgtKmh, double dvKmh))
                AddSpeedBars(prims, cx, cy + 10.1 * pxDeg, pxDeg, fontSmall, curKmh, tgtKmh, dvKmh,
                             Math.Abs(dvKmh) >= 5);

            // 转向辅助挂在航向带下面：航向带 −12.5°、指针 +1.6°、航向数字 −10.2°，
            // 横带放 −7.6°，标签顶到 −8.95°，与数字留 1.2° 空隙，往下也不碰 FPM。
            // 「在航向指示下面」比放到屏幕下方更直观：两个都是「该往哪」的读数，视线不用来回找。
            if (_opt.TurnAssist is { } ta)
                AddTurnAssistBand(prims, cx, cy - 7.6 * pxDeg, pxDeg, fontSmall, ta);

            return;
        }

        // 数据链收到的长机目标坡度：一行小字，证明广播真的到了。
        // 位置与长机自己的坡度横带同高（−7.6°），两种角色切换时视线不用重新找。
        if (_opt.LeadTargetBankDeg is double leadBank)
        {
            string bankDir = leadBank >= 0 ? "R" : "L";
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text,
                Text = string.Format(L10n.Get(LangScope.Alerts, "guide.leadBank"), bankDir,
                                     Math.Abs(leadBank).ToString("0")),
                Align = HudAlign.Center, FontSize = fontSmall, Color = _opt.WarnColor,
                Points = { (cx, cy - 7.6 * pxDeg) },
            });
        }

        // ---- 垂直/爬升阶段 ----
        // 两阶段：先爬到高度层，横向引导才开始。所以这一段必须在 `Guide is null` 的
        // 早退**之前**画，否则爬升阶段什么都看不到。
        //   Priority（爬升阶段）：只给爬升率，不带米数 —— 米数是给「已经在编队里微调」用的；
        //   AtTarget：高度一致，一小行暗字，不占视觉。
        if (_opt.Vertical is { } v)
        {
            string text;
            if (v.Priority)
            {
                text = (v.ErrorM > 0 ? "\u2191 " : "\u2193 ")
                       + Units.VerticalSpeedText(Math.Abs(v.RateMs), _opt.LengthUnit);
            }
            else if (v.AtTarget)
            {
                text = L10n.Get(LangScope.Alerts, "guide.altMatch");
            }
            else
            {
                text = (v.ErrorM > 0 ? "\u2191 " : "\u2193 ")
                       + Units.AltitudeGapText(Math.Abs(v.ErrorM), _opt.LengthUnit) + "   "
                       + Units.VerticalSpeedText(Math.Abs(v.RateMs), _opt.LengthUnit);
            }
            if (v.Stale) text += "   " + L10n.Get(LangScope.Alerts, "guide.vertStale");

            var vertColor = v.Priority ? _opt.WarnColor
                : v.AtTarget ? Fade(_opt.Color, 0.7) : _opt.FriendlyColor;
            if (v.Stale) vertColor = Fade(vertColor, 0.55);

            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = text, Align = HudAlign.Center,
                // 爬升阶段没有别的元素，这条就是全场唯一读数，给大字号
                FontSize = v.Priority ? fontSmall * 1.9 : fontSmall * 1.1,
                Color = vertColor,
                // 爬升阶段放 9.2°：FPM 圈画在 cy + 迎角（3–6°），6.5° 时大字会和圈的下缘压上
                Points = { (cx, v.Priority ? cy + 9.2 * pxDeg : cy + 13.0 * pxDeg) },
            });

            // 远距例外：被甩开太远时，爬升阶段也放一行距离。
            // 只放距离 —— 圈/航向/油门仍然等高度到位，两阶段的分界不变。
            // 位置 11.5°：大字本体占 8.7–9.7°（字号 1.05°），这里留 1.4° 空隙。
            if (v.Priority && v.FarRangeM is double far)
            {
                double farGapPx = 0.55 * pxDeg;
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = FormatRangeShort(far), Align = HudAlign.Right,
                    FontSize = fontSmall * 1.15, Color = Fade(_opt.WarnColor, 0.85),
                    Points = { (cx - farGapPx, cy + 11.5 * pxDeg) },
                });
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text,
                    Text = "\u2192 " + Units.DistancePlain(v.FarTargetM ?? far, _opt.LengthUnit),
                    Align = HudAlign.Left, FontSize = fontSmall * 1.15,
                    Color = Fade(_opt.WarnColor, 0.6),
                    Points = { (cx + farGapPx, cy + 11.5 * pxDeg) },
                });
            }
        }

        // ---- 找不到长机：说明是哪一种，别让飞行员对着空屏猜 ----
        if (_opt.FormationHint.Length > 0)
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = _opt.FormationHint, Align = HudAlign.Center,
                FontSize = font * 1.15, Color = _opt.WarnColor,
                // 7.6°：FPM 最高到 6.7°（迎角上限 6 + 半径 0.7），再往上会贴字
                Points = { (cx, cy + 7.6 * pxDeg) },
            });
        }
        else if (_opt.FormationLinkText.Length > 0)
        {
            // 连上谁了：正常状态的一行确认，不抢眼（比错误提示小一号）
            // 放在 +4.9°：+7.2° 是「左转/右转」引导大字、+7.6° 是找不到长机的提示，
            // 原来也挤在 +7.6°，和转向那一行直接叠在一起。
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = _opt.FormationLinkText, Align = HudAlign.Center,
                FontSize = font * 0.95, Color = _opt.FormationLinkOk ? _opt.Color : _opt.WarnColor,
                Points = { (cx, cy + 4.9 * pxDeg) },
            });
        }

        if (_opt.Guide is not { } g) return;

        var col = _opt.Color;

        // ---- 引导圈：把飞行矢量标记（FPM）横移到圈里 ----
        // 纵向必须和 FPM 用同一个基准：FPM 画在 cy + (迎角 + 配平) 处，圈原来钉死在 cy，
        // 巡航迎角 3–5° 时两者天然差半屏，飞行员怎么修都套不上。
        // 上限 6°：大迎角（拉杆过猛）时让圈停住，免得压到下面的文字行。
        if (Math.Abs(g.TurnDeg) >= 0.6)
        {
            double ox = cx + Math.Clamp(g.TurnDeg, -60.0, 60.0) * pxDeg;
            double oy = cy + Math.Clamp(s.AoaDeg + _opt.FpmTrimDeg, -4.0, 6.0) * pxDeg;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Circle, Radius = 0.55 * pxDeg, Width = 1.8, Color = col,
                Points = { (ox, oy) },
            });
        }

        // ---- 编队完成：给长机的「可以开始机动了」信号 ----
        // 只在刚到位那 3 秒出现，之后靠引导继续维持，不常驻（常驻会变成噪音）。
        if (!string.IsNullOrEmpty(_opt.FormationNotice))
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text,
                Text = _opt.FormationNotice,
                Align = HudAlign.Center,
                FontSize = fontSmall * 1.35,
                Color = col,
                Points = { (cx, cy + 2.85 * pxDeg) },
            });
        }

        // ---- 0) 长机转弯：为什么下面的角度比目视看到的大 ----
        // 提前量把机头指向长机的未来位置，转弯时这个数值会比"长机在哪"大十几到二十几度。
        // 不说一句，飞行员会以为引导跳了。只在真的在转弯时出现，平飞完全不占视觉。
        if (g.OverG)
        {
            // 超过阈值：不是"数值为什么大"，而是"跟不住了"—— 直接换成警告，别让飞行员以为在正常引导
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text,
                Text = string.Format(L10n.Get(LangScope.Alerts, "guide.turnGWarn"), g.TurnG),
                Align = HudAlign.Center,
                FontSize = fontSmall * 1.25,
                Color = _opt.WarnColor,
                Points = { (cx, cy + 3.45 * pxDeg) },
            });
        }
        else if (Math.Abs(g.LeadRateDeg) >= 1.5)
        {
            int rate = (int)Math.Round(Math.Abs(g.LeadRateDeg));
            string turnTpl = L10n.Get(LangScope.Alerts, g.LeadRateDeg > 0 ? "guide.leadTurnR" : "guide.leadTurnL");
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = string.Format(turnTpl, rate), Align = HudAlign.Center,
                FontSize = fontSmall * 1.1,
                // 数据链来的用正常色，本地估算的淡一档 —— 数值可信度不同，别让飞行员以为是同一个精度
                Color = Fade(col, g.LeadFromLink ? 0.85 : 0.55),
                Points = { (cx, cy + 3.45 * pxDeg) },
            });
        }

        // ---- 1) 往哪转：TurnDeg 是相对方位，+ = 友机在右侧 = 右转 ----
        double turn = g.TurnDeg;
        while (turn > 180) turn -= 360;
        while (turn < -180) turn += 360;
        int deg = (int)Math.Round(Math.Abs(turn));

        string dir;
        if (deg <= 3)
        {
            dir = L10n.Get(LangScope.Alerts, "guide.aligned");
        }
        else
        {
            string tpl = L10n.Get(LangScope.Alerts, turn > 0 ? "guide.right" : "guide.left");
            dir = string.Format(tpl, deg);
        }

        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = dir, Align = HudAlign.Center,
            FontSize = font * 1.55, Color = col, Points = { (cx, cy + 7.2 * pxDeg) },
        });

        // ---- 目标速度：合并进速度带 ----
        // 原来这里画一条独立横条（轴线 + 绿点 + 琥珀三角 + 一串数字），占掉中心下方一整行。
        // 现在只把目标速度交给速度带：带子上直接一个琥珀三角，和「现在多快」在同一根尺上，
        // 不用在屏幕两个位置之间来回对。加速度条另有竖条（在带子里，加粗）。
        _opt.FormationTargetKmh = g.CurrentKmh + g.DeltaKmh;
        // ---- 2) 现在多远 → 目标多远 ----
        // 两块分开定位而不是拼一个字符串：连续空格在渲染里会被压缩，拼起来会糊成一坨。
        // 目标距离也画出来：只说"820m"飞行员不知道要追到多少，"820m → 400m"一眼就明白。
        string range = FormatRangeShort(g.RangeM);
        string target = Units.DistancePlain(g.TargetRangeM, _opt.LengthUnit);

        double gapPx = 0.55 * pxDeg;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = range, Align = HudAlign.Right, FontSize = fontSmall * 1.25,
            Color = Fade(col, 0.85), Points = { (cx - gapPx, cy + 10.4 * pxDeg) },
        });
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = "\u2192 " + target, Align = HudAlign.Left, FontSize = fontSmall * 1.25,
            Color = Fade(col, 0.6), Points = { (cx + gapPx, cy + 10.4 * pxDeg) },
        });

        // ---- 3) 油门：加/减速给数值，稳定时给"保持" ----
        if (g.Action != FormationAction.None)
        {
            bool hold = g.Action == FormationAction.Hold;
            string act = L10n.Get(LangScope.Alerts, hold ? "guide.hold"
                : g.Action == FormationAction.Accelerate ? "guide.accel" : "guide.decel");

            // 差值数字不在这里画了：它跟着本机速度框走（在 AddSpeedTape 里），
            // 「我现在多少、还差多少」必须挨着同一个框，放到下方那一行又变成两处对数字。

            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = act, Align = HudAlign.Center,
                FontSize = fontSmall * 1.15, Color = hold ? col : _opt.WarnColor,
                Points = { (cx, cy + 9.6 * pxDeg) },
            });
        }
    }

    /// <summary>
    /// 长机坡度横带：一条水平刻度带，绿标 = 当前坡度，琥珀标 = 目标坡度，下方一句该压多还是回。
    /// <para>左右各 60°，所以刻度带的「长度」就是坡度本身；不用圆环是因为圆环在长机模式下
    /// 与航向语义冲突（僚机的圈代表该飞的航向）。</para>
    /// </summary>
    private void AddTurnAssistBand(List<HudPrim> prims, double cx, double y, double pxDeg,
                                   double fontSmall, TurnAssistCue cue)
    {
        const double halfDeg = 60.0;
        double half = 9.0 * pxDeg;
        double perDeg = half / halfDeg;

        var dim = Fade(_opt.Color, 0.55);
        var amber = _opt.WarnColor;        // 与「该飞的航向/该到的速度」同一个琥珀
        var green = _opt.Color;            // 与速度条上的「我现在在哪」同一个绿

        // 基线
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Line, Width = 1.6, Color = dim,
            Points = { (cx - half, y), (cx + half, y) },
        });

        // 刻度：每 15°，0/±30/±60 稍长
        for (var d = -60; d <= 60; d += 15)
        {
            bool major = d % 30 == 0;
            double h = (major ? 0.62 : 0.4) * pxDeg;
            double x = cx + d * perDeg;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = 1.2, Color = Fade(_opt.Color, major ? 0.75 : 0.45),
                Points = { (x, y - h), (x, y + h) },
            });
        }

        // 中止位姿：目标坡度过大时钳到端头，用短箭头提示「不止这么多」
        double Clamp(double deg) => Math.Clamp(deg, -halfDeg, halfDeg);
        double xNow = cx + Clamp(cue.BankNowDeg) * perDeg;
        double xTgt = cx + Clamp(cue.TargetBankDeg) * perDeg;

        // 目标坡度：琥珀三角箭头，尖端指向基线。
        // ★ 原来是一根和「当前坡度」同形状的竖线，只靠颜色和高度区分 —— 扫一眼分不清
        //   哪个是「现在」哪个是「该去的」。换成三角形之后形状本身就是语义。
        double arrowTip = y + 0.9 * pxDeg;
        double arrowBase = y - 0.45 * pxDeg;
        double arrowHalf = 0.55 * pxDeg;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Polyline, Width = 3.2, Color = amber,
            Points =
            {
                (xTgt, arrowTip), (xTgt - arrowHalf, arrowBase),
                (xTgt + arrowHalf, arrowBase), (xTgt, arrowTip),
            },
        });

        // 当前坡度：绿色竖标（更高，一眼看到「我现在在哪」）
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Line, Width = 3.6, Color = green,
            Points = { (xNow, y - 1.05 * pxDeg), (xNow, y + 1.05 * pxDeg) },
        });

        // 上图左：目标 G；图右：现在 → 目标
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = cue.TargetG.ToString("F1") + "G",
            Align = HudAlign.Left, FontSize = fontSmall,
            Color = amber, Points = { (cx - half, y - 1.35 * pxDeg) },
        });
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text,
            Text = Math.Abs(cue.BankNowDeg).ToString("0") + "° → " + Math.Abs(cue.TargetBankDeg).ToString("0") + "°",
            Align = HudAlign.Right, FontSize = fontSmall,
            Color = Fade(_opt.Color, 0.85), Points = { (cx + half, y - 1.35 * pxDeg) },
        });

        // 下：指令。持平时用绿色（说明到位了），否则用琥珀
        string key = cue.Arming ? "guide.turnArming"
            : cue.Action == TurnAssistAction.Hold ? "guide.turnHold"
            : cue.Action == TurnAssistAction.BankMore ? "guide.turnMore" : "guide.turnLess";
        var cueColor = !cue.Arming && cue.Action == TurnAssistAction.Hold ? green : amber;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = L10n.Get(LangScope.Alerts, key),
            Align = HudAlign.Center, FontSize = fontSmall * 1.05,
            Color = cueColor, Points = { (cx, y + 1.55 * pxDeg) },
        });
    }

    /// <summary>
    /// 画「我在哪 / 该到哪」的速度条和「推多少油门」的加速度条。
    /// </summary>
    /// <param name="yTop">速度条轴线的纵坐标；数字在 +0.9°、加速度条在 +2.0°。</param>
    /// <param name="currentKmh">本机真空速。&lt;=1 视为未知，不画速度条（加速度条仍可画）。</param>
    /// <param name="targetKmh">目标真空速。轴心就是它。</param>
    /// <param name="deltaKmh">建议的加减速量，决定加速度条上点的位置。</param>
    /// <param name="showAccel">是否画加速度条。僚机传「有引导动作」，长机传「差值够大」——
    /// 由调用方决定，两条路径的判据本来就不一样。</param>
    private void AddSpeedBars(List<HudPrim> prims, double cx, double yTop, double pxDeg, double fontSmall,
                              double currentKmh, double targetKmh, double deltaKmh, bool showAccel)
    {
        var col = _opt.Color;

        // ---- 速度条：轴心 = 目标速度，实心点 = 本机真空速 ----
        // 只给一个「+80」飞行员还得自己心算现在多少、要到多少；给一对绝对标记之后，
        // 「我在哪、该到哪」直接可读，点往轴心靠就说明修对了。
        if (currentKmh > 1)
        {
            double by = yTop;
            // 半宽 2.2°：1.6° 在 1080p 下全长只有 50 px，缺口几十 km/h 时点几乎贴着轴心看不出来。
            double half = 2.2 * pxDeg;
            double frac = FormationBarScale.SpeedFrac(currentKmh, targetKmh);

            // 轴线 + 两端端点：没有端点的横线读不出"量程"，加两笔就成了一把尺
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = 1.4, Color = Fade(col, 0.55),
                Points = { (cx - half, by), (cx + half, by) },
            });
            foreach (double endX in new[] { cx - half, cx + half })
            {
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Line, Width = 1.4, Color = Fade(col, 0.75),
                    Points = { (endX, by - 0.20 * pxDeg), (endX, by + 0.20 * pxDeg) },
                });
            }
            // 轴心 = 目标速度：琥珀色三角扎在轴上，表示「系统希望到这里」。
            // 原来是根半透明细刻度，和当前点的形状太像，飞行员分不清哪个是"该到"。
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Polyline, Width = 1.8, Color = _opt.WarnColor,
                Points =
                {
                    (cx - 0.34 * pxDeg, by - 0.74 * pxDeg),
                    (cx + 0.34 * pxDeg, by - 0.74 * pxDeg),
                    (cx, by - 0.16 * pxDeg),
                    (cx - 0.34 * pxDeg, by - 0.74 * pxDeg),
                },
            });
            // 本机速度：实心块（短粗竖线 —— 渲染器不消费 Filled，画圆只会得到空心环）。
            // 宽度 0.44° 对刻度线的 2 px，形状差异足够大，扫一眼就知道哪个是"现在"。
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = 0.44 * pxDeg, Color = col,
                Points = { (cx + frac * half, by - 0.30 * pxDeg), (cx + frac * half, by + 0.30 * pxDeg) },
            });

            // 数字：现在 → 目标。两块分开定位，连续空格在渲染里会被压掉。
            double gapV = 0.55 * pxDeg;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = Units.SpeedText(currentKmh, _opt.SpeedUnit),
                Align = HudAlign.Right, FontSize = fontSmall * 1.25,
                Color = Fade(col, 0.90), Points = { (cx - gapV, by + 0.9 * pxDeg) },
            });
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text,
                Text = "\u2192 " + Units.SpeedText(targetKmh, _opt.SpeedUnit) + " " + Units.SpeedLabel(_opt.SpeedUnit),
                Align = HudAlign.Left, FontSize = fontSmall * 1.25,
                Color = Fade(col, 0.60), Points = { (cx + gapV, by + 0.9 * pxDeg) },
            });
        }

        // ---- 加速度条：中点 = 不用动油门，向右 = 该加速、向左 = 该减速 ----
        if (showAccel)
        {
            double frac = FormationBarScale.AccelFrac(deltaKmh);
            double ay = yTop + 2.0 * pxDeg;
            double half = 1.9 * pxDeg;
            // 轴线 + 两端端点（和速度条同一套尺的读法）
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = 1.4, Color = Fade(col, 0.55),
                Points = { (cx - half, ay), (cx + half, ay) },
            });
            foreach (double endX in new[] { cx - half, cx + half })
            {
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Line, Width = 1.4, Color = Fade(col, 0.75),
                    Points = { (endX, ay - 0.18 * pxDeg), (endX, ay + 0.18 * pxDeg) },
                });
            }
            // 中点刻度（0 位）
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = 2.0, Color = Fade(col, 0.70),
                Points = { (cx, ay - 0.22 * pxDeg), (cx, ay + 0.22 * pxDeg) },
            });
            // 指示块：琥珀三角，尖端指向轴线。
            // ★ 原来是短竖线，和速度条上的绿色实心块形状几乎一样，全靠颜色区分；
            //   换成三角之后「该去哪」和「现在在哪」形状不同，扫一眼就分得开。
            //   形状与速度条的目标三角一致（都是朝下），整套界面只有一种琥珀含义。
            double tx = cx + frac * half;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Polyline, Width = 1.8, Color = _opt.WarnColor,
                Points =
                {
                    (tx - 0.34 * pxDeg, ay - 0.74 * pxDeg),
                    (tx + 0.34 * pxDeg, ay - 0.74 * pxDeg),
                    (tx, ay - 0.10 * pxDeg),
                    (tx - 0.34 * pxDeg, ay - 0.74 * pxDeg),
                },
            });
        }
    }

    /// <summary>编队模式下加速度条的线宽倍数：比普通模式粗，因为周围没有别的参照物。</summary>
    private const double FormationAccelWidth = 2.4;

    /// <summary>
    /// 编队模式的读数：速度和高度用**和普通模式一样的竖带**，加速度条加粗。
    /// <para>原来是横排三个数字（TAS / ALT / HDG），省地方但不好用 —— 数字要读，带子扫一眼
    /// 就知道自己快慢高低，和长机比也更直观。航向不再单独给：航向带顶部本来就显示当前值。</para>
    /// <para>带子在外侧，中心区域仍然留给引导，和原来「视野中心不放东西」的原则不冲突。</para>
    /// </summary>
    private void AddFormationReadout(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy,
                                     double pxDeg, double line, double font, double fontSmall)
    {
        // useTas: 编队引导按真空速算，带子必须同一口径，否则目标三角和引导数字对不上
        AddSpeedTape(prims, s, cx, cy, pxDeg, line, font, fontSmall,
                     FormationAccelWidth, _opt.FormationTargetKmh, useTas: true, amberAccelZero: true);
        AddAltTape(prims, s, cx, cy, pxDeg, line, font, fontSmall);
    }

    // -------------------------------------------------------------------- tapes

    /// <param name="accelScale">
    /// 加速度竖条的线宽倍数。普通模式 1.0；编队模式传更大值 —— 那边视野里没有别的东西，
    /// 细线看不清，但带子本身的线宽不能跟着变粗，否则和普通模式长得不一样了。
    /// </param>
    /// <param name="targetKmh">
    /// 目标速度。给了就在带子上画一个琥珀三角（位置就在那个速度上）——
    /// 编队时「我该飞多快」和「我现在多快」必须落在同一根尺上才比得出来。
    /// </param>
    /// <param name="useTas">
    /// true 用真空速、false 用指示空速。编队引导按 TAS 算（长机按马赫飞），
    /// 所以编队模式必须用 TAS，否则目标三角和引导给的数字对不上。
    /// </param>
    private void AddSpeedTape(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy, double pxDeg,
        double line, double font, double fontSmall, double accelScale = 1.0,
        double? targetKmh = null, bool useTas = false, bool amberAccelZero = false)
    {
        // 布局微调：整体水平/垂直偏移 + 字号缩放（只作用本带，不碰判定）。
        // 位置偏移两种模式都生效；字号缩放不乘。
        var lay = _opt.Layout;
        cy += lay.SpeedOffsetY * pxDeg;
        font *= lay.SpeedScale;
        fontSmall *= lay.SpeedScale;
        double x = cx - (_speedOffsetDeg + lay.SpeedOffsetX) * pxDeg;
        double span = ModuleParam("speedTape", "spanDeg", TapeHalfSpanDeg) * pxDeg;
        double pxPerKmh = 1.5 * pxDeg / 50.0;   // 50 km/h per 1.5 deg
        var col = _opt.Color;
        double shownKmh = useTas ? s.TasKmh : s.IasKmh;

        // 刻度按**显示单位**生成，位置换算回 km/h 再落点：这样英制下刻度落在整数节上，
        // 而不是把「每 50 km/h」的刻度改写成 27、54、81 这种读不顺的数字。
        // 公制分支（Kmh）下 kmhPer=1、step=50/100，与原实现完全等价。
        var speedUnit = _opt.SpeedUnit;
        double kmhPerUnit = Units.KmhPerSpeedUnit(speedUnit);
        double tickStep = Units.SpeedTickStep(speedUnit);
        double majorStep = Units.SpeedMajorStep(speedUnit);
        double shownDisp = shownKmh / kmhPerUnit;
        double rangeDisp = span / pxPerKmh / kmhPerUnit;

        prims.Add(new HudPrim { Kind = HudPrimKind.Line, Width = line, Color = col, Points = { (x, cy - span), (x, cy + span) } });

        double startV = Math.Floor((shownDisp - rangeDisp) / tickStep) * tickStep;
        for (double v = startV; v <= shownDisp + rangeDisp; v += tickStep)
        {
            if (v < 0) continue;
            double y = cy + (shownDisp - v) * (pxPerKmh * kmhPerUnit);
            if (Math.Abs(y - cy) > span) continue;
            bool major = Math.Abs(v % majorStep) < 0.01;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = line, Color = Fade(col, 0.8),
                Points = { (x + (major ? -1.0 : -0.6) * pxDeg, y), (x, y) },
            });
            if (major && Math.Abs(y - cy) > 2.8 * pxDeg)
            {
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = ((int)Math.Round(v)).ToString("0"),
                    Align = HudAlign.Right, FontSize = fontSmall, Color = Fade(col, 0.7),
                    Points = { (x - 2.6 * pxDeg, y) },
                });
            }
        }

        bool overspeed = _opt.OverspeedAlert;
        AddBoxedText(prims, x - 0.6 * pxDeg, cy, Units.SpeedText(shownKmh, speedUnit), font, HudAlign.Right,
            overspeed ? _opt.DangerColor : col, line, pxDeg);
        if (prims.Count > 0 && prims[^1].Kind == HudPrimKind.Text)
            prims[^1].SlotId = overspeed ? "overspeed" : "value";

        // 差值贴在**本机速度框**正下方，按框的**左边缘**左对齐。
        // ★ 原来右对齐到框的右边缘，数字紧贴速度带，会和刻度短横线挤在一起，
        //   负号那一位也容易被带子压掉；左对齐后整行落在框下、远离带子。
        // 按 10 km/h 取整 —— 编队时「加 80」够用，没人照着个位数修油门。英制取整到 5 kt。
        if (targetKmh is double tgt2 && tgt2 > 1)
        {
            int dvShow = Units.SpeedDelta(tgt2 - shownKmh, speedUnit);
            if (dvShow != 0)
            {
                string curText = Units.SpeedText(shownKmh, speedUnit);
                double boxLeft = (x - 0.6 * pxDeg) - BoxWidthDeg(curText, font);
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text,
                    Text = (dvShow > 0 ? "+" : "-") + Math.Abs(dvShow).ToString(),
                    Align = HudAlign.Left, FontSize = fontSmall * 0.95,
                    Color = Fade(_opt.WarnColor, 0.9),
                    Points = { (boxLeft, cy + 1.55 * pxDeg) },
                });
            }
        }

        // 目标速度：带子左侧一个朝右的琥珀三角，尖端贴在带上。
        // 左边离刻度数字（-2.6°）还有余量，右边要让给加速度条。
        if (targetKmh is double tgt && tgt > 1)
        {
            double tY = cy + (shownKmh - tgt) * pxPerKmh;
            bool offTape = Math.Abs(tY - cy) > span;
            tY = Math.Clamp(tY, cy - span, cy + span);
            double tipX = x - 0.35 * pxDeg;
            double baseX = x - 1.15 * pxDeg;
            double halfH = 0.5 * pxDeg;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Polyline, Width = 2.0,
                // 出量程时**不变暗**：它是唯一的目标指示，钳在端头已经说明「还在更外面」，
                // 再压暗就等于看不见了。改由文字那边补一句具体差多少。
                Color = _opt.WarnColor,
                Points = { (tipX, tY), (baseX, tY - halfH), (baseX, tY + halfH), (tipX, tY) },
            });
        }

        // Longitudinal acceleration (dTAS/dt) takes the slot the Mach readout used to occupy;
        // Mach moves one row down. Both sit INSIDE the speed tape.
        // 引导模式（编队）只留少数读数，单位必须跟数字写在一起；普通模式不加，保持画面干净。
        string accText = "ACC " + _opt.AccelMs2.ToString("+0.0;-0.0");
        if (_opt.FormationOnly) accText += " " + Units.AccelUnitLabel;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = accText,
            Align = HudAlign.Left, FontSize = fontSmall,
            Color = Math.Abs(_opt.AccelMs2) > 5 ? _opt.WarnColor : Fade(col, 0.9),
            Points = { (x + 1.7 * pxDeg, cy + 2.6 * pxDeg) },
        });
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = "M " + s.Mach.ToString("0.00"),
            Align = HudAlign.Left, FontSize = fontSmall, Color = Fade(col, 0.9),
            Points = { (x + 1.7 * pxDeg, cy + 4.1 * pxDeg) },
        });

        // Acceleration trend bar, mirroring the vertical-speed bar on the altitude tape.
        // Both bars share the same baseline (cy) and get a short tick so the zero is readable.
        double accLen = Math.Clamp(Math.Abs(_opt.AccelMs2) * 0.50 * pxDeg, 0, 5.0 * pxDeg);   // 0-10 m/s^2 maps to 0-5 deg
        double accBarX = x + 1.3 * pxDeg;   // between the tape and the readouts
        double accW = line * accelScale;
        // 零位基准的颜色：编队模式用琥珀（绿色在那边统一表示「实际值」，基准得是另一个颜色），
        // 普通模式保持原来的淡绿 —— 那边绿色本来就同时扮演刻度和基准，改了反而多出一种颜色。
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Line, Width = accW,
            Color = amberAccelZero ? Fade(_opt.WarnColor, 0.9) : Fade(col, 0.55),
            Points = { (accBarX - 0.25 * pxDeg, cy), (accBarX + 0.25 * pxDeg, cy) },
        });
        if (accLen > 0.15 * pxDeg)
        {
            double dir = _opt.AccelMs2 >= 0 ? -1 : 1;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = accW, Color = Fade(col, 0.85),
                Points = { (accBarX, cy), (accBarX, cy + dir * accLen) },
            });
        }
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = Units.SpeedCapsLabel(_opt.SpeedUnit),
            Align = HudAlign.Right, FontSize = fontSmall * 0.85, Color = Fade(col, 0.5),
            Points = { (x - 4.6 * pxDeg, cy - 3.4 * pxDeg) },
        });
    }

    private void AddAltTape(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy, double pxDeg,
        double line, double font, double fontSmall)
    {
        // 布局微调：与速度带同一套做法。位置偏移两种模式都生效，字号不乘。
        var lay = _opt.Layout;
        cy += lay.AltOffsetY * pxDeg;
        font *= lay.AltScale;
        fontSmall *= lay.AltScale;
        double x = cx + (_altOffsetDeg + lay.AltOffsetX) * pxDeg;
        double span = TapeHalfSpanDeg * pxDeg;
        double pxPerM = 1.5 * pxDeg / 100.0;    // 100 m per 1.5 deg
        double tapeAlt = _opt.AltTapeM;
        var col = _opt.Color;

        // 和速度带同一套做法：刻度按显示单位生成（m 100/200、ft 250/500），位置换算回米。
        // 公制下 metresPerUnit=1、step=100/200，与原实现逐字节等价。
        var lengthUnit = _opt.LengthUnit;
        double metresPerUnit = Units.MetresPerLengthUnit(lengthUnit);
        double tickStep = Units.AltTickStep(lengthUnit);
        double majorStep = Units.AltMajorStep(lengthUnit);
        double altDisp = tapeAlt / metresPerUnit;
        double rangeDisp = span / pxPerM / metresPerUnit;

        prims.Add(new HudPrim { Kind = HudPrimKind.Line, Width = line, Color = col, Points = { (x, cy - span), (x, cy + span) } });

        double startV = Math.Floor((altDisp - rangeDisp) / tickStep) * tickStep;
        for (double v = startV; v <= altDisp + rangeDisp; v += tickStep)
        {
            if (v < 0) continue;
            double y = cy + (altDisp - v) * (pxPerM * metresPerUnit);
            if (Math.Abs(y - cy) > span) continue;
            bool major = Math.Abs(v % majorStep) < 0.01;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = line, Color = Fade(col, 0.8),
                Points = { (x, y), (x + (major ? 1.0 : 0.6) * pxDeg, y) },
            });
            if (major && Math.Abs(y - cy) > 2.8 * pxDeg)
            {
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = ((int)Math.Round(v)).ToString("0"),
                    Align = HudAlign.Left, FontSize = fontSmall, Color = Fade(col, 0.7),
                    Points = { (x + 2.6 * pxDeg, y) },
                });
            }
        }

                // Radar altitude on the tape turns amber below 50 m and red below 10 m.
        HudColor tapeColor = col;
        if (_opt.AltTapeIsRadar)
        {
            if (tapeAlt < 10) tapeColor = _opt.DangerColor;
            else if (tapeAlt < 50) tapeColor = _opt.WarnColor;
        }
        AddBoxedText(prims, x + 0.6 * pxDeg, cy, Units.LengthText(tapeAlt, lengthUnit), font, HudAlign.Left, tapeColor, line, pxDeg);
        if (prims.Count > 0 && prims[^1].Kind == HudPrimKind.Text)
            prims[^1].SlotId = _opt.AltTapeIsRadar ? "radarAlt" : "value";
        if (_opt.AltTapeIsRadar)
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = "RA",
                Align = HudAlign.Left, FontSize = fontSmall * 0.85, Color = Fade(tapeColor, 0.8),
                Points = { (x + 2.2 * pxDeg, cy - 2.4 * pxDeg) },
            });
        }

        // Vertical-speed trend bar: same baseline (cy) as the acceleration bar, with a tick.
        double vyLen = Math.Clamp(Math.Abs(s.VyMs) * 0.05 * pxDeg, 0, 5.0 * pxDeg);   // 0-100 m/s maps to 0-5 deg
        double vyBarX = x - 1.3 * pxDeg;   // between the tape and the V/S readout
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Line, Width = line, Color = Fade(col, 0.55),
            Points = { (vyBarX - 0.25 * pxDeg, cy), (vyBarX + 0.25 * pxDeg, cy) },
        });
        if (vyLen > 0.15 * pxDeg)
        {
            double dir = s.VyMs >= 0 ? -1 : 1;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = line, Color = Fade(col, 0.85),
                Points = { (vyBarX, cy), (vyBarX, cy + dir * vyLen) },
            });
        }
        // Vertical speed sits INSIDE the altitude tape (towards the screen centre).
        // 普通模式不标单位（单位制是玩家自己选的）；引导模式下必须标 —— 那边只剩几个读数，
        // 屏幕上没有带子位置的上下文可以帮忙判断口径。
        string vsText = "V/S " + (s.VyMs >= 0 ? "+" : "") + Units.VerticalSpeedNumber(s.VyMs, lengthUnit);
        if (_opt.FormationOnly) vsText += " " + Units.VerticalSpeedUnitLabel(lengthUnit);
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = vsText, SlotId = "climbRate.value",
            Align = HudAlign.Right, FontSize = fontSmall, Color = Fade(col, 0.9),
            Points = { (x - 1.5 * pxDeg, cy + 2.6 * pxDeg) },
        });
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = Units.LengthCapsLabel(lengthUnit),
            Align = HudAlign.Left, FontSize = fontSmall * 0.85, Color = Fade(col, 0.5),
            Points = { (x + 4.6 * pxDeg, cy - 3.4 * pxDeg) },
        });
    }

    private void AddHeadingTape(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy, double pxDeg,
        double line, double font, double fontSmall)
    {
        // 布局微调：航向带上下偏移 + 字号缩放。位置偏移两种模式都生效，字号不乘。
        var lay = _opt.Layout;
        font *= lay.HeadingScale;
        fontSmall *= lay.HeadingScale;
        double y = cy - (_headingOffsetDeg + lay.HeadingOffsetY) * pxDeg;
        double span = ModuleParam("heading", "spanDeg", HeadingHalfSpanDeg) * pxDeg;
        double pxPer10Deg = ModuleParam("heading", "pixelsPer10Deg", 2.4) * pxDeg;
        double labelEvery = Math.Max(1, ModuleParam("heading", "labelEveryDeg", 30));
        double tickEvery = Math.Max(1, ModuleParam("heading", "tickEveryDeg", 10));
        double showValue = ModuleParam("heading", "showValue", 1);
        double valueTens = ModuleParam("heading", "valueTens", 0);
        double showCurrent = ModuleParam("heading", "showCurrentMark", 1);
        double labelFont = fontSmall * Math.Max(0.2, ModuleParam("heading", "labelFontScale", 1));
        var col = _opt.Color;

        prims.Add(new HudPrim { Kind = HudPrimKind.Line, Width = line, Color = col, Points = { (cx - span, y), (cx + span, y) } });

        double hdg = s.HeadingDeg;
        double rangeDeg = span / Math.Max(0.001, pxPer10Deg / 10.0);
        double first = Math.Ceiling((hdg - rangeDeg) / tickEvery) * tickEvery;
        for (double d = first; d <= hdg + rangeDeg; d += tickEvery)
        {
            double x = cx + (d - hdg) * pxPer10Deg / 10.0;
            if (Math.Abs(x - cx) > span) continue;
            bool major = Math.Abs(d % labelEvery) < 0.01;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = line, Color = Fade(col, 0.8),
                Points = { (x, y), (x, y + (major ? 0.9 : 0.5) * pxDeg) },
            });
            if (major)
            {
                int label = ((int)Math.Round(d) % 360 + 360) % 360;
                // 2-digit heading labels (e.g. every 10 deg) wrap 360 to "36", not "00".
                var labelText = (label / 10).ToString("00");
                if (label == 0 && Math.Abs(d) > 0.5 && labelEvery < 29.9) labelText = "36";
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Text, Text = labelText,
                    Align = HudAlign.Center, FontSize = labelFont, Color = Fade(col, 0.8),
                    Points = { (x, y - 0.9 * pxDeg) },
                });
            }
        }

        if (showCurrent > 0.5)
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Polyline, Width = line, Color = col, SlotId = "currentMark",
                Points =
                {
                    (cx - 0.7 * pxDeg, y + 1.6 * pxDeg),
                    (cx, y + 0.35 * pxDeg),
                    (cx + 0.7 * pxDeg, y + 1.6 * pxDeg),
                },
            });
        }
        if (showValue > 0.5)
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text,
                Text = valueTens > 0.5
                    ? (((int)Math.Round(hdg / 10) % 36 + 36) % 36).ToString("00")
                    : ((int)Math.Round(hdg) % 360).ToString("000"),
                SlotId = "value",
                Align = HudAlign.Center, FontSize = font, Color = col,
                Points = { (cx, y + 2.3 * pxDeg) },
            });
        }

        // ---- 目标航向：琥珀色三角（绿色三角 = 我现在朝哪，琥珀 = 系统希望我朝哪）----
        // 画在带上方、标签下方那一窄条：不压刻度数字，也不会和当前航向三角混在一起。
        if (_opt.TargetHeadingDeg is double tgtHdg)
        {
            double rel = tgtHdg - hdg;
            while (rel > 180) rel -= 360;
            while (rel < -180) rel += 360;
            double hx = cx + rel * pxPer10Deg / 10.0;
            if (Math.Abs(hx - cx) <= span)
            {
                prims.Add(new HudPrim
                {
                    Kind = HudPrimKind.Polyline, Width = 1.8, Color = _opt.WarnColor, SlotId = "targetMark",
                    Points =
                    {
                        (hx - 0.42 * pxDeg, y - 0.80 * pxDeg),
                        (hx + 0.42 * pxDeg, y - 0.80 * pxDeg),
                        (hx, y - 0.12 * pxDeg),
                        (hx - 0.42 * pxDeg, y - 0.80 * pxDeg),
                    },
                });
            }
        }
    }

    // ---------------------------------------------------------------------- fpm

    private void AddFpm(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy, double pxDeg, double line)
    {
        // Body-fixed: no attitude needed. AoA moves the velocity vector down, AoS sideways.
        double fx = cx + s.AosDeg * _opt.FpmAosSign * pxDeg;   // sign is a convention, see config
        double fy = cy + (s.AoaDeg + _opt.FpmTrimDeg) * pxDeg;
        double r = 0.7 * pxDeg;
        var col = _opt.Color;

        prims.Add(new HudPrim { Kind = HudPrimKind.Circle, Radius = r, Width = line, Color = col, Points = { (fx, fy) } });
        prims.Add(new HudPrim { Kind = HudPrimKind.Line, Width = line, Color = col, Points = { (fx - r * 2.4, fy), (fx - r * 1.2, fy) } });
        prims.Add(new HudPrim { Kind = HudPrimKind.Line, Width = line, Color = col, Points = { (fx + r * 1.2, fy), (fx + r * 2.4, fy) } });
        prims.Add(new HudPrim { Kind = HudPrimKind.Line, Width = line, Color = col, Points = { (fx, fy - r), (fx, fy - r * 1.8) } });
    }

    // --------------------------------------------------------------- data block

    private void AddDataBlock(List<HudPrim> prims, TelemetrySnapshot s, double cx, double cy, double pxDeg, double font)
    {
        // Fixed position even in the aiming layout: only the tapes move outwards, the numeric
        // block (G / AOA / FUEL / ALT) must not jump around.
        double x = cx - TapeOffsetDeg * pxDeg;
        // 数值块挂在带子下沿（TapeHalfSpanDeg + 1.6）。布局微调给一个**独立**的上下偏移，
        // 不再跟着带子走 —— 用户下移速度带时，数值块留原地，两者真正分开。
        // 字号缩放只作用这一块的字体，行距（font*1.45）跟着一起变。
        var lay = _opt.Layout;
        double y = cy + (TapeHalfSpanDeg + 1.6 + 2.0 * _blend) * pxDeg + lay.DataBlockOffsetY * pxDeg;
        double blockFont = font * lay.DataBlockScale;
        double rowH = blockFont * 1.45;
        double valueX = x + 4.2 * pxDeg;
        var col = _opt.Color;

        void Row(string id, string label, string value, HudColor c, string? stateSlot = null)
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = label, SlotId = id + ".label",
                Align = HudAlign.Left, FontSize = blockFont, Color = Fade(c, 0.6),
                Points = { (x - 1.2 * pxDeg, y) },
            });
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = value, SlotId = stateSlot ?? id + ".value",
                Align = HudAlign.Right, FontSize = blockFont, Color = c,
                Points = { (valueX, y) },
            });
            y += rowH;
        }

        // Positive and negative load factors have separate limits:
        //   +9 G warn / +12 G danger, -2 G warn / -4 G danger.
        double g = s.NyG;
        HudColor gColor = g >= 12.0 ? _opt.DangerColor
                        : g >= 9.0 ? _opt.WarnColor
                        : g <= -4.0 ? _opt.DangerColor
                        : g <= -2.0 ? _opt.WarnColor
                        : col;
        Row("g", "G", s.NyG.ToString("0.0"), gColor,
            g >= 12.0 || g <= -4.0 ? "gDanger" : g >= 9.0 || g <= -2.0 ? "gWarn" : null);
        Row("aoa", L10n.Get(LangScope.Alerts, "aoa"), s.AoaDeg.ToString("0.0"), col);
        // Endurance instead of raw fuel mass: estimated from the measured fuel-flow rate.
        if (_opt.EnduranceSeconds >= 0)
        {
            int secs = (int)_opt.EnduranceSeconds;
            string endText = $"{secs / 60}:{secs % 60:00}";
            var endColor = _opt.EnduranceSeconds < 120 ? _opt.DangerColor
                         : _opt.EnduranceSeconds < 300 ? _opt.WarnColor
                         : col;
            Row("fuel", L10n.Get(LangScope.Alerts, "label.fuel"), endText, endColor,
                _opt.EnduranceSeconds < 120 ? "fuelDanger" : _opt.EnduranceSeconds < 300 ? "fuelWarn" : null);
        }
        else
        {
            Row("fuel", L10n.Get(LangScope.Alerts, "label.fuel"), "--:--", col);
        }
        Row("alt", L10n.Get(LangScope.Alerts, "label.alt"), Units.LengthText(s.AltM, _opt.LengthUnit), col);
        if (!string.IsNullOrEmpty(_opt.GridText)) Row("grid", L10n.Get(LangScope.Alerts, "label.grid"), _opt.GridText, col);
    }


    /// <summary>
    /// Boxed, blinking GEAR / FLAPS transit warnings. They sit near the centre (not inside the
    /// numeric block) but share the aiming layout's vertical offset so the whole cluster still
    /// travels together on Z.
    /// </summary>
    /// <summary>Diagnostic block: raw configuration channel values and the derived flags.</summary>
    private void AddConfigDebug(List<HudPrim> prims, double cx, double cy, double pxDeg, double fontSmall)
    {
        if (!_opt.ConfigDebug || _opt.ConfigDebugLines.Length == 0) return;

        double x = cx + 9.0 * pxDeg;
        double y = cy + 13.0 * pxDeg;
        double line = 1.25 * pxDeg;
        double lw = Math.Max(1.0, 0.035 * pxDeg);
        foreach (string text in _opt.ConfigDebugLines)
        {
            AddBoxedTextFixed(prims, x, y, 11.0, text, fontSmall * 0.9, _opt.Color, lw, pxDeg);
            y += line;
        }
    }


    private void AddGearFlaps(List<HudPrim> prims, double cx, double cy, double pxDeg, double font)
    {
        // Fixed slots, never stacked: GEAR / FLAPS / AIRBRAKE (and the two alert slots) always live
        // on the same row so the position itself carries the meaning. All boxes share one width so
        // the column edges line up; the text is centred inside.
        bool phaseOn = _opt.ForceTransitVisible || (Environment.TickCount64 / 260) % 2 == 0;

        const double rowStepDeg = 1.9;
        const double boxWidthDeg = 5.0;
        double lineWidth = Math.Max(1.0, 0.045 * pxDeg);
        double leftX = cx - 7.2 * pxDeg;
        double rightX = cx - 1.8 * pxDeg;
        // 布局微调：构型提示上下偏移 + 字号缩放。位置偏移两种模式都生效，字号不乘。
        var lay = _opt.Layout;
        font *= lay.TransitScale;
        double baseY = cy + 8.3 * pxDeg + 2.0 * _blend * pxDeg + lay.TransitOffsetY * pxDeg;

        double gearY = baseY;
        double flapsY = baseY + rowStepDeg * pxDeg;
        double brakeY = baseY + 2 * rowStepDeg * pxDeg;

        // ---- left column: GEAR / FLAPS / AIRBRAKE ----
        if (_opt.GearTransitActive && !string.IsNullOrEmpty(_opt.GearTransitText))
        {
            if (phaseOn)
                AddBoxedTextFixed(prims, leftX, gearY, boxWidthDeg, _opt.GearTransitText, font, _opt.WarnColor, lineWidth, pxDeg);
        }
        else if (_opt.GearConfirmActive && !string.IsNullOrEmpty(_opt.GearConfirmText))
        {
            AddBoxedTextFixed(prims, leftX, gearY, boxWidthDeg, _opt.GearConfirmText, font, Fade(_opt.Color, 0.95), lineWidth, pxDeg);
        }
        else if (_opt.GearDownSteady)
        {
            AddBoxedTextFixed(prims, leftX, gearY, boxWidthDeg, L10n.Get(LangScope.Alerts, "gear.down"), font, Fade(_opt.Color, 0.9), lineWidth, pxDeg);
        }

        if (_opt.FlapsTransitActive && !string.IsNullOrEmpty(_opt.FlapsTransitText))
        {
            if (phaseOn)
                AddBoxedTextFixed(prims, leftX, flapsY, boxWidthDeg, _opt.FlapsTransitText, font, _opt.WarnColor, lineWidth, pxDeg);
        }
        else if (_opt.FlapsDeployed)
        {
            AddBoxedTextFixed(prims, leftX, flapsY, boxWidthDeg, L10n.Get(LangScope.Alerts, "label.flaps") + " " + _opt.FlapsSteadyText, font,
                Fade(_opt.WarnColor, 0.85), lineWidth, pxDeg);
        }

        if (_opt.AirbrakeTransitActive && !string.IsNullOrEmpty(_opt.AirbrakeTransitText))
        {
            // A-10 decelerons wobble on every roll, so their box stays solid; others blink.
            if (_opt.DeceleronAirbrake || phaseOn)
                AddBoxedTextFixed(prims, leftX, brakeY, boxWidthDeg, _opt.AirbrakeTransitText, font, _opt.WarnColor, lineWidth, pxDeg);
        }
        else if (_opt.AirbrakeDeployed)
        {
            AddBoxedTextFixed(prims, leftX, brakeY, boxWidthDeg, _opt.AirbrakeSteadyText, font, Fade(_opt.WarnColor, 0.85), lineWidth, pxDeg);
        }

        // ---- right column: BINGO (row 1) / AOA (row 2) ----
        if (_opt.BingoFuelAlert && phaseOn)
            AddBoxedTextFixed(prims, rightX, gearY, BoxWidthDeg(L10n.Get(LangScope.Alerts, "bingo"), font, pxDeg, boxWidthDeg), L10n.Get(LangScope.Alerts, "bingo"), font, _opt.WarnColor, lineWidth, pxDeg);
        if (_opt.AoaWarnAlert && phaseOn)
            AddBoxedTextFixed(prims, rightX, flapsY, BoxWidthDeg(L10n.Get(LangScope.Alerts, "aoa"), font, pxDeg, boxWidthDeg), L10n.Get(LangScope.Alerts, "aoa"), font, _opt.DangerColor, lineWidth, pxDeg);
    }

    private void AddTerrainAlerts(List<HudPrim> prims, double cx, double cy, double pxDeg, double font)
    {
        if (!_opt.PullUpAlert && !_opt.SinkRateAlert) return;
        if (!(_opt.ForceTransitVisible || (Environment.TickCount64 / 250) % 2 == 0)) return;

        double lineWidth = Math.Max(1.0, 0.05 * pxDeg);

        if (_opt.PullUpAlert)
        {
            // Same height as the ACC / V/S readouts, centred between them.
            AddBoxedText(prims, cx, cy + 2.6 * pxDeg, L10n.Get(LangScope.Alerts, "pullup"), font, HudAlign.Center,
                _opt.DangerColor, lineWidth, pxDeg);
        }
        if (_opt.SinkRateAlert)
        {
            AddBoxedText(prims, cx, cy + 4.8 * pxDeg, L10n.Get(LangScope.Alerts, "sinkrate"), font, HudAlign.Center,
                _opt.WarnColor, lineWidth, pxDeg);
        }
    }

    /// <summary>
    /// 一次性提示行：画在屏幕中下（构型提示块下方）。成功/失败共用同一格，
    /// 内容由宿主（<see cref="HudOptions.NoticeText"/>）决定，2.5 s 自动过期。
    /// <para>不闪烁：它是「刚才那件事的结果」，不是持续告警 —— 闪起来反而像 STALL。</para>
    /// </summary>
    private void AddNotice(List<HudPrim> prims, double cx, double cy, double pxDeg, double font)
    {
        if (string.IsNullOrEmpty(_opt.NoticeText)) return;
        if (Environment.TickCount64 >= _opt.NoticeUntilTicks) return;

        double lineWidth = Math.Max(1.0, 0.045 * pxDeg);
        var col = _opt.NoticeWarn ? _opt.WarnColor : Fade(_opt.Color, 0.95);
        // 构型提示列的最下面一行（brakeY = baseY + 2×1.9 ≈ cy+12.1）再往下 2°：不压任何读数。
        double y = cy + 14.4 * pxDeg + 2.0 * _blend * pxDeg;
        AddBoxedText(prims, cx, y, _opt.NoticeText, font * 0.92, HudAlign.Center, col, lineWidth, pxDeg);
    }

    /// <summary>Blinking STALL boxes, same column as REDUCE SPEED but one row higher.</summary>
    private void AddStallAlert(List<HudPrim> prims, double cx, double cy, double pxDeg, double font)
    {
        if (_opt.StallWarnLevel <= 0) return;
        if (!(_opt.ForceTransitVisible || (Environment.TickCount64 / 220) % 2 == 0)) return;

        double lineWidth = Math.Max(1.0, 0.05 * pxDeg);
        double boxWidthDeg = BoxWidthDeg(L10n.Get(LangScope.Alerts, "reducespeed"), font * 0.92, pxDeg, 5.4);
        double y = cy - 1.5 * pxDeg;                 // one row above the REDUCE SPEED boxes
        var col = _opt.StallWarnLevel >= 2 ? _opt.DangerColor : _opt.WarnColor;

        // Same (animating) tape offset as the readouts, so it stays aligned in the aiming layout.
        double tapeLeft = cx - _tapeOffsetDeg * pxDeg;
        double tapeRight = cx + _tapeOffsetDeg * pxDeg;
        var stallW = BoxWidthDeg(L10n.Get(LangScope.Alerts, "stall"), font * 0.92, pxDeg, boxWidthDeg);
        AddBoxedTextFixed(prims, tapeLeft + 2.0 * pxDeg, y, stallW, L10n.Get(LangScope.Alerts, "stall"), font * 0.92, col, lineWidth, pxDeg);
        AddBoxedTextFixed(prims, tapeRight - 2.0 * pxDeg - stallW * pxDeg, y, stallW, L10n.Get(LangScope.Alerts, "stall"),
            font * 0.92, col, lineWidth, pxDeg);
    }


    /// <summary>Blinking "REDUCE SPEED" boxes above the ACC and V/S readouts.</summary>
    private void AddOverspeedAlert(List<HudPrim> prims, double cx, double cy, double pxDeg, double font)
    {
        if (!_opt.OverspeedAlert) return;
        if (!(_opt.ForceTransitVisible || (Environment.TickCount64 / 250) % 2 == 0)) return;

        double lineWidth = Math.Max(1.0, 0.05 * pxDeg);
        double boxWidthDeg = BoxWidthDeg(L10n.Get(LangScope.Alerts, "reducespeed"), font * 0.92, pxDeg, 5.4);
        double y = cy + 0.9 * pxDeg;

        // The readouts sit 2 deg inside the tapes, so the boxes use the same (animating) tape
        // offset - otherwise they would drift away from ACC / V-S when the aiming layout is on.
        double tapeLeft = cx - _tapeOffsetDeg * pxDeg;
        double tapeRight = cx + _tapeOffsetDeg * pxDeg;
        var rsW = BoxWidthDeg(L10n.Get(LangScope.Alerts, "reducespeed"), font * 0.92, pxDeg, boxWidthDeg);
        AddBoxedTextFixed(prims, tapeLeft + 2.0 * pxDeg, y, rsW, L10n.Get(LangScope.Alerts, "reducespeed"), font * 0.92,
            _opt.DangerColor, lineWidth, pxDeg);
        AddBoxedTextFixed(prims, tapeRight - 2.0 * pxDeg - rsW * pxDeg, y, rsW, L10n.Get(LangScope.Alerts, "reducespeed"),
            font * 0.92, _opt.DangerColor, lineWidth, pxDeg);
    }

    private (double X, double Y, double Font, double FontSmall) NavLayout(
        double cx, double cy, double pxDeg, double font, double fontSmall)
    {
        var lay = _opt.Layout;
        font *= lay.NavScale;
        fontSmall *= lay.NavScale;
        var x = cx + 7.8 * pxDeg;
        var y = cy + 10.4 * pxDeg + 2.0 * _blend * pxDeg + lay.NavOffsetY * pxDeg;
        return (x, y, font, fontSmall);
    }

    private void AddNavFriendly(List<HudPrim> prims, double cx, double cy, double pxDeg, double font, double fontSmall)
    {
        var (x, y, _, fs) = NavLayout(cx, cy, pxDeg, font, fontSmall);
        if (string.IsNullOrEmpty(_opt.NavFriendly)) return;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = _opt.NavFriendly,
            ModuleId = "navFriendly", SlotId = "value",
            Align = HudAlign.Left, FontSize = fs, Color = Fade(_opt.Color, 0.85),
            Points = { (x, y) },
        });
    }

    private void AddNavEnemy(List<HudPrim> prims, double cx, double cy, double pxDeg, double font, double fontSmall)
    {
        var (x, y, _, fs) = NavLayout(cx, cy, pxDeg, font, fontSmall);
        if (!string.IsNullOrEmpty(_opt.NavFriendly)) y += 1.55 * pxDeg;
        if (string.IsNullOrEmpty(_opt.NavEnemy)) return;
        if (_opt.EnemyAirfieldAlert)
        {
            if ((Environment.TickCount64 / 300) % 2 != 0) return;
            double lw = Math.Max(1.0, 0.045 * pxDeg);
            AddBoxedText(prims, x, y, _opt.NavEnemy, fs * 0.95, HudAlign.Left, _opt.WarnColor, lw, pxDeg);
            if (prims.Count > 0 && prims[^1].Kind == HudPrimKind.Text)
            { prims[^1].ModuleId = "navEnemy"; prims[^1].SlotId = "value"; }
            return;
        }
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = _opt.NavEnemy,
            ModuleId = "navEnemy", SlotId = "value",
            Align = HudAlign.Left, FontSize = fs, Color = Fade(_opt.WarnColor, 0.9),
            Points = { (x, y) },
        });
    }

    private void AddNavUnits(List<HudPrim> prims, double cx, double cy, double pxDeg, double fontSmall)
    {
        var (x, y, _, fs) = NavLayout(cx, cy, pxDeg, fontSmall, fontSmall);
        if (!string.IsNullOrEmpty(_opt.NavFriendly)) y += 1.55 * pxDeg;
        if (!string.IsNullOrEmpty(_opt.NavEnemy)) y += 1.55 * pxDeg;
        foreach (var unit in new[] { _opt.NavUnit1, _opt.NavUnit2 })
        {
            if (string.IsNullOrEmpty(unit)) continue;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Text, Text = unit,
                ModuleId = "navUnits", SlotId = "value",
                Align = HudAlign.Left, FontSize = fs * 0.92, Color = Fade(_opt.Color, 0.80),
                Points = { (x, y) },
            });
            y += 1.45 * pxDeg;
        }
    }

    private void AddEdgeReturn(List<HudPrim> prims, double cx, double cy, double pxDeg, double font)
    {
        var (_, _, nf, _) = NavLayout(cx, cy, pxDeg, font, font);
        if (!_opt.EdgeWarning || !(_opt.ForceTransitVisible || (Environment.TickCount64 / 320) % 2 == 0)) return;
        double lineWidth = Math.Max(1.0, 0.045 * pxDeg);
        AddBoxedText(prims, cx, cy + 6.5 * pxDeg,
            L10n.Get(LangScope.Alerts, "return") + " " + _opt.EdgeArrow, nf, HudAlign.Center, _opt.DangerColor, lineWidth, pxDeg);
        if (prims.Count > 0 && prims[^1].Kind == HudPrimKind.Text)
        { prims[^1].ModuleId = "edgeReturn"; prims[^1].SlotId = "value"; }
    }

    private void AddSourceLabel(List<HudPrim> prims, AttitudeSolution att, double cx, double cy, double pxDeg, double font)
    {
        string text = att.Source switch
        {
            AttitudeSource.Game => "AHRS GAME",
            AttitudeSource.Estimated => "AHRS EST",
            _ => "AHRS N/A",
        };
        var col = att.Source == AttitudeSource.Estimated ? _opt.WarnColor : Fade(_opt.Color, 0.55);
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = text, Align = HudAlign.Left, FontSize = font, Color = col,
            Points = { (cx + (_tapeOffsetDeg - 3.0) * pxDeg, cy + (TapeHalfSpanDeg + 1.6) * pxDeg) },
        });
    }

    // ------------------------------------------------------------------ helpers

    private static double SmoothStep(double t) => t * t * (3 - 2 * t);

    /// <summary>
    /// Box width in degrees, sized to the given text so a longer/shorter translation still fits.
    /// 0.62 * fontSize per glyph is a good average for the HUD's monospace-ish font.
    /// </summary>
    /// <summary>
    /// Approximate text width in em: ASCII digits/letters are ~0.62 em in the HUD font while CJK
    /// glyphs are full-width, so localised labels need a wider box than their character count.
    /// </summary>
    private static double TextWidthEm(string text)
    {
        double w = 0;
        foreach (var ch in text) w += ch < 0x80 ? 0.62 : 1.0;
        return w;
    }

    private static double BoxWidthDeg(string text, double fontSize, double pxDeg, double minimum)
    {
        var em = Math.Max(1.8, TextWidthEm(text));
        var widthPx = em * fontSize + fontSize * 1.1;
        return Math.Max(minimum, widthPx / Math.Max(1.0, pxDeg));
    }

    private static HudColor Fade(HudColor c, double a) =>
        new(c.R, c.G, c.B, (byte)Math.Clamp((int)(c.A * Math.Clamp(a, 0, 1)), 0, 255));

    /// <summary>Screen-space (non-rotated) segment; used by body-fixed reference marks.</summary>
    private static void AddSegment(List<HudPrim> prims, double x1, double y1, double x2, double y2,
        double width, HudColor color)
    {
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Line, Width = width, Color = color,
            Points = { (x1, y1), (x2, y2) },
        });
    }

    private static void AddRotatedSegment(List<HudPrim> prims, double cx, double cy,
        double x1, double y1, double x2, double y2, double cos, double sin, double width, HudColor color, bool dashed)
    {
        if (!dashed)
        {
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = width, Color = color,
                Points = { Rot(cx, cy, x1, y1, cos, sin), Rot(cx, cy, x2, y2, cos, sin) },
            });
            return;
        }

        double dx = x2 - x1, dy = y2 - y1;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1) return;
        const int dashes = 7;
        for (int i = 0; i < dashes; i++)
        {
            double t0 = (double)i / dashes;
            double t1 = t0 + 0.55 / dashes;
            double ax = x1 + dx * t0, ay = y1 + dy * t0;
            double bx = x1 + dx * t1, by = y1 + dy * t1;
            prims.Add(new HudPrim
            {
                Kind = HudPrimKind.Line, Width = width, Color = color,
                Points = { Rot(cx, cy, ax, ay, cos, sin), Rot(cx, cy, bx, by, cos, sin) },
            });
        }
    }

    private static void AddRotatedText(List<HudPrim> prims, double cx, double cy, double x, double y,
        string text, double font, HudAlign align, double cos, double sin, HudColor color)
    {
        var p = Rot(cx, cy, x, y, cos, sin);
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = text, Align = align, FontSize = font, Color = color,
            Points = { p },
        });
    }

    private static (double X, double Y) Rot(double cx, double cy, double x, double y, double cos, double sin) =>
        (cx + x * cos - y * sin, cy + x * sin + y * cos);

    /// <summary>Box with a fixed width so a whole column of alerts lines up; text stays centred.</summary>
    private void AddBoxedTextFixed(List<HudPrim> prims, double left, double y, double widthDeg,
        string text, double font, HudColor color, double line, double pxDeg)
    {
        double w = widthDeg * pxDeg;
        double h = font * 1.45;
        double top = y - h / 2;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Polyline, Width = line, Color = color,
            Points = { (left, top), (left + w, top), (left + w, top + h), (left, top + h), (left, top) },
        });
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = text, Align = HudAlign.Center, FontSize = font, Color = color,
            Points = { (left + w / 2, y) },
        });
    }

    /// <summary>
    /// 带框读数的框宽（像素口径与渲染器一致）。抽出来是因为「本机速度框下方的差值」
    /// 必须知道框的左边缘在哪 —— 两处各写一份公式，改字号时必然错位。
    /// </summary>
    private double BoxWidthDeg(string text, double font)
        => Math.Max(font * 2.0, TextWidthEm(text) * font + font * 0.35);

    private void AddBoxedText(List<HudPrim> prims, double x, double y, string text, double font, HudAlign align,
        HudColor color, double line, double pxDeg)
    {
        double w = BoxWidthDeg(text, font);
        double h = font * 1.45;
        double left = align == HudAlign.Right ? x - w : (align == HudAlign.Center ? x - w / 2 : x);
        double top = y - h / 2;
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Polyline, Width = line, Color = color,
            Points = { (left, top), (left + w, top), (left + w, top + h), (left, top + h), (left, top) },
        });
        prims.Add(new HudPrim
        {
            Kind = HudPrimKind.Text, Text = text, Align = HudAlign.Center, FontSize = font, Color = color,
            Points = { (left + w / 2, y) },
        });
        _ = pxDeg;
    }
}






















































