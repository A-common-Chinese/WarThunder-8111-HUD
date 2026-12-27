// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3 or later.

namespace WtHud.Customization;

/// <summary>
/// One entry of the telemetry field reference: the expression variable name, the raw 8111
/// output it comes from (endpoint + key), its canonical unit and a short human description.
/// The workbench variable picker shows only <see cref="Name"/>; the reference popup shows
/// the raw output, unit, group and description.
/// </summary>
public sealed record HudFieldInfo(
    string Name,
    string Group,
    string Label,
    string Raw,
    string Unit,
    string Description,
    string Stability = "stable");

/// <summary>
/// Single source of truth for the telemetry field list exposed to custom HUD expressions,
/// the editor workbench and the MCP catalog.  Legacy variable names stay unchanged; new
/// fields carry a <c>.state</c> / <c>.indicators</c> suffix naming their 8111 endpoint.
/// Ground-vehicle-only fields (army, crew_*, stabilizer, ...) are deliberately not listed.
/// </summary>
public static class HudFieldCatalog
{
    public const string Core = "core";
    public const string Map = "map";
    public const string Engine = "engine";
    public const string Config = "config";
    public const string Gauges = "gauges";
    public const string Controls = "controls";
    public const string Weapons = "weapons";
    public const string Derived = "derived";
    public const string Meta = "meta";

    public static readonly IReadOnlyList<(string Key, string Label)> Groups = new[]
    {
        (Core, "核心飞行"),
        (Map, "地图、POI 与地形"),
        (Engine, "发动机"),
        (Config, "构型与告警灯"),
        (Gauges, "G 表与传统仪表"),
        (Controls, "操纵与配平"),
        (Weapons, "武器与告警灯"),
        (Derived, "聚合与派生"),
        (Meta, "状态与能力"),
    };

    public static IReadOnlyList<HudFieldInfo> Fields { get; } = Build();
    public static IReadOnlyDictionary<string, HudFieldInfo> ByName { get; } =
        Fields.ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);

    public static string GroupLabel(string key) =>
        Groups.FirstOrDefault(g => g.Key == key).Label ?? key;

    private static List<HudFieldInfo> Build()
    {
        var list = new List<HudFieldInfo>();
        void Add(string name, string group, string label, string raw, string unit, string desc,
                 string stability = "stable")
            => list.Add(new HudFieldInfo(name, group, label, raw, unit, desc, stability));

        // ---- legacy expression names (kept byte-for-byte for existing layouts) ----
        Add("ias", Core, "指示空速", "/state IAS, km/h", "km/h", "指示空速（IAS）");
        Add("iasKmh", Core, "指示空速", "/state IAS, km/h", "km/h", "兼容别名 → ias");
        Add("tas", Core, "真空速", "/state TAS, km/h", "km/h", "真空速（TAS）");
        Add("tasKmh", Core, "真空速", "/state TAS, km/h", "km/h", "兼容别名 → tas");
        Add("mach", Core, "马赫数", "/state M", "Mach", "马赫数；兼容别名 → mach.state");
        Add("alt", Core, "海拔高度", "/state H, m", "m", "气压/海拔高度（兼容别名 → altM）");
        Add("altM", Core, "海拔高度", "/state H, m", "m", "兼容别名 → alt");
        Add("vy", Core, "垂直速度", "/state Vy, m/s", "m/s", "爬升/下降率");
        Add("vyMs", Core, "垂直速度", "/state Vy, m/s", "m/s", "兼容别名 → vy");
        Add("aoa", Core, "迎角", "/state AoA, deg", "°", "迎角 AoA");
        Add("aoaDeg", Core, "迎角", "/state AoA, deg", "°", "兼容别名 → aoa");
        Add("aos", Core, "侧滑角", "/state AoS, deg", "°", "侧滑角 AoS");
        Add("aosDeg", Core, "侧滑角", "/state AoS, deg", "°", "兼容别名 → aos");
        Add("ny", Core, "法向过载", "/state Ny", "G", "法向过载 Ny");
        Add("gLoad", Core, "法向过载", "/state Ny", "G", "兼容别名 → ny");
        Add("rollRate", Core, "滚转角速度", "/state Wx, deg/s", "°/s", "滚转角速度 Wx");
        Add("rollRateDegS", Core, "滚转角速度", "/state Wx, deg/s", "°/s", "兼容别名 → rollRate");
        Add("heading", Core, "航向", "/indicators compass", "°", "罗盘航向（原生仪表）");
        Add("headingDeg", Core, "航向", "/indicators compass", "°", "兼容别名 → heading");
        Add("fuel", Core, "当前燃油量", "/state Mfuel, kg", "kg", "当前燃油量；兼容别名 → fuel.state");
        Add("fuelKg", Core, "当前燃油量", "/state Mfuel, kg", "kg", "兼容别名 → fuel");
        Add("fuel0", Core, "满油基准量", "/state Mfuel0, kg", "kg", "满油基准量 Mfuel0");
        Add("fuel0Kg", Core, "满油基准量", "/state Mfuel0, kg", "kg", "兼容别名 → fuel0");
        Add("radioAlt", Core, "雷达高度", "/state radio_altitude（缺则 /indicators radio_altitude）", "m",
            "离地雷达高度；原始值按机型可能为 ft，内部已×0.3048 换算为 m");
        Add("radioAltM", Core, "雷达高度", "/state radio_altitude（缺则 /indicators radio_altitude）", "m", "兼容别名 → radioAlt");
        Add("gear", Config, "起落架位置", "/state gear, %", "%", "0=收起，100=放下；兼容别名 → gear.state");
        Add("gearPercent", Config, "起落架位置", "/state gear, %", "%", "兼容别名 → gear");
        Add("flaps", Config, "襟翼位置", "/state flaps, %", "%", "襟翼位置；兼容别名 → flaps.state");
        Add("flapsPercent", Config, "襟翼位置", "/state flaps, %", "%", "兼容别名 → flaps");
        Add("airbrake", Config, "减速板位置", "/state airbrake, %", "%", "减速板位置；兼容别名 → airbrake.state");
        Add("airbrakePercent", Config, "减速板位置", "/state airbrake, %", "%", "兼容别名 → airbrake");
        Add("vne", Core, "Vne 限制速度", "/indicators vne", "m/s", "座舱 Vne（超速阈值；缺失=机型不提供）");
        Add("vneMs", Core, "Vne 限制速度", "/indicators vne", "m/s", "兼容别名 → vne");
        Add("turnRate", Gauges, "转弯仪", "/indicators turn", "原始值", "仪表 turn 原始值（旧名 turnRateDegS；量纲随机型）");
        Add("turnRateDegS", Gauges, "转弯仪", "/indicators turn", "原始值", "兼容别名 → turnRate");
        Add("pitch", Gauges, "俯仰角", "/indicators aviahorizon_pitch", "°", "原生仪表俯仰角；缺失=机型不提供");
        Add("pitchDeg", Gauges, "俯仰角", "/indicators aviahorizon_pitch", "°", "兼容别名 → pitch");
        Add("bank", Gauges, "滚转角", "/indicators aviahorizon_roll（取反；缺则 bank）", "°",
            "原生仪表滚转角；优先 aviahorizon_roll 取反，缺失时回退 bank");
        Add("bankDeg", Gauges, "滚转角", "/indicators aviahorizon_roll（取反；缺则 bank）", "°", "兼容别名 → bank");
        Add("aoaIndexer", Core, "迎角指示器", "/indicators aoa_indexer1", "原始值", "座舱 AOA indexer（缺失=机型不提供）");
        Add("fuelFrac", Derived, "燃油余量比例", "派生：Mfuel / Mfuel0", "0..1", "燃油余量比例");
        Add("flightPathAngle", Derived, "航迹倾角", "派生：asin(Vy / TAS)", "°", "由 Vy 与 TAS 派生的航迹倾角 γ");
        Add("iasAccel", Derived, "IAS 加速度", "派生：IAS 约 1.2 s 窗口最小二乘斜率", "m/s²",
            "基于指示空速的纵向加速度（正=加速）；预测 VNE 告警用这一路，与 TAS 的 accel 区分");
        Add("elapsed", Derived, "快照时间", "派生：快照时间（秒）", "s", "HUD 运行时间");
        Add("elapsedSeconds", Derived, "快照时间", "派生：快照时间（秒）", "s", "兼容别名 → elapsed");
        Add("seq", Derived, "轮询序号", "派生：轮询序号", "—", "遥测轮询序号");
        Add("valid", Meta, "数据有效", "/state valid 或 /indicators valid", "bool", "任一来源 valid 即为 true");
        Add("inflight", Meta, "飞行中", "派生：valid 且 IAS > 30 km/h", "bool", "是否已离地飞行");
        Add("hasHeading", Meta, "有航向", "/indicators compass 是否存在", "bool", "机型是否提供罗盘航向");
        Add("stateValid", Meta, "state 有效", "/state valid", "bool", "/state 本次是否有效");
        Add("indicatorsValid", Meta, "indicators 有效", "/indicators valid", "bool", "/indicators 本次是否有效");
        Add("hasNativeAttitude", Meta, "有原生姿态", "/indicators aviahorizon_pitch / bank 是否存在", "bool",
            "机型是否提供原生姿态仪表");
        Add("hasAmmo", Meta, "有弹药计数", "/indicators ammo_counter1..4 是否存在", "bool", "是否提供弹药计数");
        Add("hasFuelIndicator", Meta, "有燃油仪表", "/indicators fuel 是否存在", "bool", "是否提供燃油仪表值");
        Add("hasAltimeterIndicator", Meta, "有高度表", "/indicators altitude_hour 是否存在", "bool", "是否提供传统高度表");
        Add("hasVariometer", Meta, "有升降速度表", "/indicators vario 是否存在", "bool", "是否提供升降速度表");
        Add("vehicle", Meta, "载具类型", "/indicators type", "text", "8111 机型/载具标识");
        Add("vehicleType", Meta, "载具类型", "/indicators type", "text", "兼容别名 → vehicle");

        // ---- /map_obj.json point_of_interest (current POI / CCRP / GNSS aiming point) ----
        Add("poiX", Map, "POI 地图 X 坐标", "/map_obj.json point_of_interest.x", "0..1",
            "当前 POI（火控/CCRP/GNSS 瞄准点）的归一化地图 X 坐标（0..1，向东增大）；没有 point_of_interest 时为 Missing。8111 只给当前 POI，无高度", "raw");
        Add("poiY", Map, "POI 地图 Y 坐标", "/map_obj.json point_of_interest.y", "0..1",
            "当前 POI 的归一化地图 Y 坐标（0..1，向南增大，与自机/机场同一地图坐标系）；没有 point_of_interest 时为 Missing", "raw");
        Add("poiValid", Map, "有 POI", "/map_obj.json point_of_interest 是否存在", "bool",
            "当前 /map_obj.json 是否存在 point_of_interest（POI）；false 时 poiX/poiY 为 Missing");
        Add("terrainElevation", Map, "当前地形高程", "离线地图模块 feed：terrainElevationM（本地地形栅格双线性采样）", "m",
            "当前自机地图坐标处的地形高程（米，来自可选“离线地图模块”的实时 feed）；模块未运行/缓存未加载/过期时为 Missing", "raw");
        Add("terrainAgl", Map, "地形离地高", "离线地图模块 feed：terrainAglM = H − terrainElevationM", "m",
            "地形估算 AGL = H − terrainElevation（米，来自可选“离线地图模块”）；只含地形表面，不含树冠/建筑；模块未运行时为 Missing", "raw");
        Add("agl", Map, "有效离地高（AGL）", "优先 /indicators radio_altitude；否则离线地图模块 terrainAgl", "m",
            "单一生效 AGL 变量（米）：真实雷达高度优先（按 radarAltUnit 换算）；消失后保持最后雷达值 400 ms 再切离线模块 terrainAgl；都没有时 Missing。真实雷达原始值仍是 radioAlt");
        Add("aglSource", Map, "AGL 来源", "派生：radio / terrain / Missing", "text",
            "有效 AGL 的来源：radio=真实雷达高度（含消失后 400 ms 保持期），terrain=地形估算 AGL（离线地图模块），都没有时为 Missing");

        // ---- /state engine families (new, suffixed .state) ----
        var stateFamilies = new (string Key, string Label, string Unit, string RawFmt, string Desc)[]
        {
            ("throttle", "油门", "%", "throttle {0}, %", "油门百分比（>100 表示加力/过推力）"),
            ("rpm", "转速", "rpm", "RPM {0}", "发动机转速"),
            ("thrust", "推力", "kgf", "thrust {0}, kgs", "发动机推力（原始 kgs，按 kgf 计）"),
            ("manifold", "进气压力", "atm", "manifold pressure {0}, atm", "进气歧管压力"),
            ("oilTemp", "机油温度", "°C", "oil temp {0}, C", "机油温度"),
            ("waterTemp", "水温", "°C", "water temp {0}, C", "冷却液温度"),
            ("power", "功率", "hp", "power {0}, hp", "发动机功率"),
            ("efficiency", "效率", "%", "efficiency {0}, %", "发动机效率"),
            ("mixture", "混合比", "%", "mixture {0}, %", "混合比"),
            ("radiator", "散热器", "%", "radiator {0}, %", "散热器开度"),
            ("magneto", "磁电机档位", "原始值", "magneto {0}", "磁电机档位（原始）"),
            ("pitch", "桨距角", "°", "pitch {0}, deg", "螺旋桨/风扇桨距角"),
        };
        foreach (var fam in stateFamilies)
            for (int e = 1; e <= 4; e++)
                Add($"{fam.Key}{e}.state", Engine, $"{e} 号发动机{fam.Label}",
                    "/state " + string.Format(fam.RawFmt, e), fam.Unit,
                    fam.Desc + "；/state 发动机族，缺失=该机型无此发动机数据");

        // duplicate state aliases for existing names
        Add("mach.state", Core, "马赫数（/state）", "/state M", "Mach", "/state 来源；与 mach.indicators 同名成对");
        Add("gear.state", Config, "起落架位置（/state）", "/state gear, %", "%", "/state 来源（0..100）");
        Add("flaps.state", Config, "襟翼位置（/state）", "/state flaps, %", "%", "/state 来源（0..100）");
        Add("airbrake.state", Config, "减速板位置（/state）", "/state airbrake, %", "%", "/state 来源（0..100）");
        Add("fuel.state", Core, "当前燃油量（/state）", "/state Mfuel, kg", "kg", "/state 来源；兼容名 fuel");
        Add("aileron.state", Controls, "副翼偏转", "/state aileron, %", "%", "舵面实际偏转 −100..100（缺失=机型不提供）");
        Add("elevator.state", Controls, "升降舵偏转", "/state elevator, %", "%", "舵面实际偏转 −100..100（缺失=机型不提供）");
        Add("rudder.state", Controls, "方向舵偏转", "/state rudder, %", "%", "舵面实际偏转 −100..100（缺失=机型不提供）");

        // ---- /indicators new fields (all suffixed .indicators) ----
        HudFieldInfo Ind(string name, string group, string label, string rawKey, string unit, string desc,
                         string stability = "stable")
        {
            var info = new HudFieldInfo(name, group, label, "/indicators " + rawKey, unit, desc, stability);
            list.Add(info);
            return info;
        }

        // config & lamps
        Ind("gear.indicators", Config, "起落架位置（仪表）", "gears", "%", "原始 0..1 ×100 换算为 %，与 gear.state 同量纲");
        Ind("gear1.indicators", Config, "起落架通道 1（仪表）", "gears1", "%", "原始 0..1 ×100 换算为 %", "raw");
        Ind("gearLampDown.indicators", Config, "起落架下位灯", "gear_lamp_down", "0/1", "起落架放下指示灯（原始 0/1）");
        Ind("gearLampUp.indicators", Config, "起落架上位灯", "gear_lamp_up", "0/1", "起落架收起指示灯（原始 0/1）");
        Ind("gearLampOff.indicators", Config, "起落架灯灭", "gear_lamp_off", "0/1", "起落架指示灯灭（原始 0/1）");
        Ind("gearsLamp.indicators", Config, "起落架告警灯", "gears_lamp", "0/1", "起落架灯组原值（原始 0/1）");
        Ind("flaps.indicators", Config, "襟翼位置（仪表）", "flaps", "%", "原始 0..1 ×100 换算为 %，与 flaps.state 同量纲");
        Ind("flaps1.indicators", Config, "襟翼通道 1（仪表）", "flaps1", "%", "原始 0..1 ×100 换算为 %", "raw");
        Ind("flapsIndicator.indicators", Config, "襟翼指示器", "flaps_indicator", "%", "原始 0..1 ×100 换算为 %（实测样本）");
        Ind("airbrake.indicators", Config, "减速板指示器", "airbrake_indicator", "%", "原始 0..1 ×100 换算为 %；与 airbrake.state 对照");
        Ind("airbrakeLever.indicators", Config, "减速板手柄", "airbrake_lever", "%", "原始 0..1 ×100 换算为 %");
        Ind("wingSweep.indicators", Config, "后掠翼手柄", "wing_sweep_lever", "原始值",
            "可变后掠翼角度/手柄原始值；可能为字符串或数值，缺失=机型不提供", "unverified");

        // core duplicates / indicator air data
        Ind("mach.indicators", Core, "马赫数（仪表）", "mach", "Mach", "仪表马赫数，与 mach.state 同名成对");
        Ind("speed.indicators", Core, "仪表速度", "speed", "km/h", "空速表原始 m/s；×3.6 换算为 km/h（实测早期喷气）");
        Ind("fuel.indicators", Core, "燃油仪表值", "fuel", "原始值（未换算）", "燃油表原始读数；与 /state Mfuel kg 不一定同量纲", "raw");
        Ind("fuel1.indicators", Core, "燃油仪表通道 1", "fuel1", "原始值（未换算）", "燃油表第二路/通道原始读数", "raw");

        // engine & fluids
        Ind("throttle.indicators", Engine, "油门仪表量（总）", "throttle", "%", "原始 0..1 ×100 换算为 %；可 >100（加力）");
        for (int e = 1; e <= 3; e++)
            Ind($"throttle{e}.indicators", Engine, $"油门仪表量（{e} 号）", $"throttle{e}", "%",
                "原始 0..1 ×100 换算为 %；与 throttleN.state 同名成对");
        Ind("rpm.indicators", Engine, "转速表（总）", "rpm", "rpm", "发动机转速表读数，与 rpm1.state 同类");
        Ind("rpm1.indicators", Engine, "转速表（通道 1）", "rpm1", "rpm", "转速表通道 1，与 rpm1.state 同名成对");
        Ind("rpmMin.indicators", Engine, "转速下限", "rpm_min", "rpm", "转速表下限刻度/原始值", "raw");
        Ind("rpm1Min.indicators", Engine, "转速下限（通道 1）", "rpm1_min", "rpm", "转速表通道 1 下限", "raw");
        Ind("rpmHour.indicators", Engine, "转速小时表", "rpm_hour", "原始值", "转速小时计读数", "raw");
        Ind("rpm1Hour.indicators", Engine, "转速小时表（通道 1）", "rpm1_hour", "原始值", "转速通道 1 小时计读数", "raw");
        Ind("oilPressure.indicators", Engine, "滑油压力", "oil_pressure", "原始值", "油压表原始读数（单位随机型）", "raw");
        Ind("oilPressure1.indicators", Engine, "滑油压力（通道 1）", "oil_pressure1", "原始值", "油压表通道 1 原始读数", "raw");
        Ind("headTemp.indicators", Engine, "缸头温度", "head_temperature", "原始值", "缸头温度原始读数", "raw");
        Ind("headTemp1.indicators", Engine, "缸头温度（通道 1）", "head_temperature1", "原始值", "缸头温度通道 1 原始读数", "raw");
        Ind("waterTemp.indicators", Engine, "水温（仪表）", "water_temperature", "原始值", "水温表原始读数；量纲随机型", "raw");
        Ind("waterTemp1.indicators", Engine, "水温（通道 1）", "water_temperature1", "原始值", "水温通道 1 原始读数", "raw");
        Ind("fuelPressure.indicators", Engine, "燃油压力", "fuel_pressure", "原始值", "燃油压力表原始读数", "raw");
        Ind("fuelPressure1.indicators", Engine, "燃油压力（通道 1）", "fuel_pressure1", "原始值", "燃油压力通道 1 原始读数", "raw");

        // G meter, traditional instruments & clocks
        Ind("gMeter.indicators", Gauges, "G 表瞬时过载", "g_meter", "G", "座舱 G 表瞬时值");
        Ind("gMeterMin.indicators", Gauges, "G 表最小过载", "g_meter_min", "G", "座舱 G 表最小读数");
        Ind("gMeterMax.indicators", Gauges, "G 表最大过载", "g_meter_max", "G", "座舱 G 表最大读数");
        Ind("vario.indicators", Gauges, "升降速度表", "vario", "m/s", "垂直速度表（实测与 /state Vy 同量级）");
        Ind("altimeterHour.indicators", Gauges, "高度表总高度", "altitude_hour", "m", "高度表高位读数（实测≈/state H；随机型）");
        Ind("altimeterMin.indicators", Gauges, "高度表低位余量", "altitude_min", "m", "高度表低位/余量读数（原始）");
        Ind("altimeter10k.indicators", Gauges, "高度表 10k 鼓轮", "altitude_10k", "m", "高度表 10k 档读数（原始，机型可用性不一）");
        Ind("clockHour.indicators", Gauges, "座舱时钟（时）", "clock_hour", "h", "座舱时钟小时");
        Ind("clockMin.indicators", Gauges, "座舱时钟（分）", "clock_min", "min", "座舱时钟分钟");
        Ind("clockSec.indicators", Gauges, "座舱时钟（秒）", "clock_sec", "s", "座舱时钟秒");
        Ind("compass1.indicators", Gauges, "罗盘通道 1", "compass1", "°", "罗盘第二通道读数", "raw");
        Ind("compass2.indicators", Gauges, "罗盘通道 2", "compass2", "°", "罗盘第三通道读数", "raw");
        Ind("bank1.indicators", Gauges, "仪表滚转通道 1", "bank1", "原始值", "滚转/侧滑辅助仪表原始值", "raw");

        // controls & trim
        Ind("trimmer.indicators", Controls, "俯仰配平量", "trimmer", "−1..1", "俯仰配平输入；只在关闭增稳/教练模式时有效");
        Ind("stickAilerons.indicators", Controls, "副翼指令轴", "stick_ailerons", "−1..1", "含配平与增稳后的最终副翼指令（高精度）");
        Ind("stickElevator.indicators", Controls, "升降舵指令轴", "stick_elevator", "−1..1", "含配平与增稳后的最终升降舵指令");
        Ind("pedals.indicators", Controls, "方向舵脚蹬指令轴", "pedals", "−1..1", "含配平与增稳后的方向舵指令");
        for (int n = 1; n <= 8; n++)
            Ind($"pedals{n}.indicators", Controls, $"脚蹬通道 {n}", $"pedals{n}", "−1..1", "多通道脚蹬输入（原始，通道语义未公开）", "raw");
        Ind("stickAilerons1.indicators", Controls, "副翼指令轴（通道 1）", "stick_ailerons1", "−1..1", "副翼指令辅助通道（原始）", "raw");
        Ind("stickElevator1.indicators", Controls, "升降舵指令轴（通道 1）", "stick_elevator1", "−1..1", "升降舵指令辅助通道（原始）", "raw");

        // weapons & warning lights
        for (int n = 1; n <= 4; n++)
            Ind($"weapon{n}.indicators", Weapons, $"武器位 {n}", $"weapon{n}", "原始值", "武器/挂点原始状态值（语义随机型）", "unverified");
        Ind("weaponLockLamp2.indicators", Weapons, "武器锁定灯 2", "weapon_lock_lamp2", "0/1", "武器锁定告警灯原始值", "unverified");
        for (int n = 1; n <= 16; n++)
            Ind($"blister{n}.indicators", Weapons, $"告警灯位 {n}", $"blister{n}", "0/1", "告警/信号灯位原始值（语义未公开）", "unverified");
        for (int n = 1; n <= 4; n++)
            Ind($"ammo{n}.indicators", Weapons, $"弹药计数 {n}", $"ammo_counter{n}", "发", "弹药计数器（-1/缺失视为 Missing）");

        // ---- aggregates (derived from /state engine families) ----
        Add("engineCount", Derived, "发动机数量", "派生：/state throttle/RPM/thrust/power 存在的最大编号", "个",
            "按 /state 发动机族推断出的发动机数量（0=无数据）");
        Add("throttleMax", Derived, "最大油门", "派生：max(/state throttle 1..4, %)", "%", "所有发动机中最大油门百分比");
        Add("rpmMax", Derived, "最大转速", "派生：max(/state RPM 1..4)", "rpm", "所有发动机中最大转速");
        Add("thrustTotal", Derived, "总推力", "派生：sum(/state thrust 1..4, kgs)", "kgf", "所有发动机推力之和");
        return list;
    }
}
