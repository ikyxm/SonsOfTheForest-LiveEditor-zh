namespace LiveEditorApp;

public enum CheatKind
{
    /// <summary>发送 "&lt;命令&gt; on" / "&lt;命令&gt; off" —— 游戏惯用的开关形式。</summary>
    OnOff,

    /// <summary>无参数命令，由游戏自行翻转状态；应用只能记录奇偶。</summary>
    Flip,

    /// <summary>执行一次且无状态。渲染时不着色。</summary>
    Action,

    /// <summary>由插件命令而非控制台处理，会回报真实状态。</summary>
    Plugin,
}

/// <summary>
/// “工具与作弊”页签中的一个按钮。
///
/// 关于开关颜色的说明：控制台无法查询“无敌现在开着吗”，因此 OnOff 和 Flip 项的
/// 颜色只反映本应用发送过的内容，不代表游戏的真实状态。在游戏内控制台切换同一项
/// 会导致不同步。Plugin 项例外——它们会读回真实状态。
///
/// 这里只列出 on|off 形式已经过验证、或符合游戏文档约定的命令。需要数值或名称
/// 参数的命令请到“控制台”页签手动输入。
/// </summary>
public sealed class CheatDef
{
    public string Label = "";
    public string Command = "";
    public CheatKind Kind = CheatKind.OnOff;

    /// <summary>扩展区中的分组标题。核心项忽略此项。</summary>
    public string Group = "";

    /// <summary>核心项始终可见，其余需点击“显示更多命令”。</summary>
    public bool Core;

    public string? Tip;

    public bool HasState => Kind != CheatKind.Action;

    public static readonly CheatDef[] All =
    {
        // ---- 核心项：最常用的作弊 ------------------------------------------------
        new() { Label = "无敌模式",      Command = "godmode",    Core = true, Tip = "免疫伤害。已验证：开启后被倒下的树砸中也不掉血。" },
        new() { Label = "隐身",          Command = "invisible",  Core = true, Tip = "敌人不再发现你。" },
        new() { Label = "无限耐力",      Command = "energyhack", Core = true, Tip = "energyhack" },
        new() { Label = "无限石材",      Command = "stonehack",  Core = true, Tip = "stonehack，已确认有效。" },
        new() { Label = "加速奔跑",      Command = "speedyrun",  Core = true },
        new() { Label = "超级跳跃",      Command = "superjump",  Core = true },
        new() { Label = "生命自动恢复",  Command = "regenhealth", Core = true },
        new() { Label = "免疫最终死亡",  Command = "blockplayerfinaldeath", Core = true, Tip = "blockplayerfinaldeath" },

        new() { Label = "无限建造材料",  Command = "restored.buildhack", Kind = CheatKind.Plugin, Core = true,
                Tip = "已被移除的 buildhack，通过 StructureCraftingSystem.InfiniteItemHack 重新启用。会读回真实状态。" },
        new() { Label = "瞬间建造",      Command = "restored.instantbuild", Kind = CheatKind.Plugin, Core = true,
                Tip = "StructureCraftingSystem.InstantBuild。会读回真实状态。" },

        new() { Label = "状态增益",      Command = "buffstats",  Kind = CheatKind.Action, Core = true, Tip = "一次性状态增益。" },
        new() { Label = "复活我",        Command = "revivelocalplayer", Kind = CheatKind.Action, Core = true, Tip = "revivelocalplayer" },

        // ---- 扩展项 -----------------------------------------------------------------
        new() { Group = "玩家",  Label = "生存模式",       Command = "survival" },
        new() { Group = "玩家",  Label = "无限原木",       Command = "loghack",     Tip = "可携带无限数量的原木。" },
        new() { Group = "玩家",  Label = "蹲伏切换",       Command = "crouchtoggle" },
        new() { Group = "玩家",  Label = "冲刺切换",       Command = "sprinttoggle" },
        new() { Group = "玩家",  Label = "假装溺水",       Command = "fakedrown" },
        new() { Group = "玩家",  Label = "睡眠冷却",       Command = "sleepcooldown" },
        new() { Group = "玩家",  Label = "治疗我",         Command = "heallocalplayer",      Kind = CheatKind.Action },
        new() { Group = "玩家",  Label = "击倒我",         Command = "knockdownlocalplayer", Kind = CheatKind.Action },
        new() { Group = "玩家",  Label = "杀死我",         Command = "killlocalplayer",      Kind = CheatKind.Action, Tip = "直接杀死你。" },

        new() { Group = "世界与时间", Label = "锁定时间",       Command = "locktimeofday" },
        new() { Group = "世界与时间", Label = "强制下雨",       Command = "forcerain" },
        new() { Group = "世界与时间", Label = "云层开关",       Command = "cloudenable" },
        new() { Group = "世界与时间", Label = "云影开关",       Command = "cloudshadowsenable" },
        new() { Group = "世界与时间", Label = "草地开关",       Command = "togglegrass",  Tip = "RedLoader 新增，已核对源码。" },
        new() { Group = "世界与时间", Label = "解锁季节",       Command = "unlockseason" },
        new() { Group = "世界与时间", Label = "清除植被",       Command = "noforest",     Kind = CheatKind.Action, Tip = "移除树木、灌木和小树对象。已核对源码。" },
        new() { Group = "世界与时间", Label = "重新长出树木",   Command = "regrowalltrees", Kind = CheatKind.Action },
        new() { Group = "世界与时间", Label = "砍倒所有树",     Command = "treescutall",  Kind = CheatKind.Action },
        new() { Group = "世界与时间", Label = "跳转时间",       Command = "jumptimeofday", Kind = CheatKind.Action },

        new() { Group = "建造", Label = "建造者模式",         Command = "buildermode" },
        new() { Group = "建造", Label = "建筑幽灵预览",       Command = "enablestructureghosts" },
        new() { Group = "建造", Label = "蓝图瞬间建造",       Command = "instantbookbuild" },
        new() { Group = "建造", Label = "完成所有蓝图",       Command = "finishblueprints", Kind = CheatKind.Action, Tip = "立即完成所有已放置的蓝图。已核对源码。" },
        new() { Group = "建造", Label = "取消所有蓝图",       Command = "cancelblueprints", Kind = CheatKind.Action, Tip = "取消所有已放置的蓝图。已核对源码。" },

        new() { Group = "敌人与 NPC", Label = "AI 无敌",      Command = "aigodmode",     Tip = "敌人变为无敌。" },
        new() { Group = "敌人与 NPC", Label = "AI 无视我",    Command = "aighostplayer", Tip = "aighostplayer —— RedLoader 新增，已核对源码。" },
        new() { Group = "敌人与 NPC", Label = "移除所有生物", Command = "removeliving",  Kind = CheatKind.Action },
        new() { Group = "敌人与 NPC", Label = "移除尸体",     Command = "removedead",    Kind = CheatKind.Action },
        new() { Group = "敌人与 NPC", Label = "触发野人袭击", Command = "creepyattackparty", Kind = CheatKind.Action },
        new() { Group = "敌人与 NPC", Label = "触发野人村庄", Command = "creepyvillage", Kind = CheatKind.Action },

        new() { Group = "物品", Label = "添加全部物品",   Command = "addallitems",    Kind = CheatKind.Action },
        new() { Group = "物品", Label = "补满所有容器",   Command = "refillcontainers", Kind = CheatKind.Action },
        new() { Group = "物品", Label = "清除地面掉落物", Command = "clearpickups",   Kind = CheatKind.Action, Tip = "移除已掉落/生成的世界拾取物。批量生成后很好用。" },
        new() { Group = "物品", Label = "清空背包",       Command = "removeallitems", Kind = CheatKind.Action, Tip = "清空你的背包。" },

        new() { Group = "显示与镜头", Label = "显示帧率",         Command = "showfps",  Tip = "开关两个方向均已验证。" },
        new() { Group = "显示与镜头", Label = "显示 HUD",          Command = "showhud" },
        new() { Group = "显示与镜头", Label = "显示 UI",           Command = "showui" },
        new() { Group = "显示与镜头", Label = "显示生命体征",     Command = "showvitals" },
        new() { Group = "显示与镜头", Label = "垂直同步切换",     Command = "togglevsync" },
        new() { Group = "显示与镜头", Label = "自由镜头",         Command = "freecamera" },
        new() { Group = "显示与镜头", Label = "自由视角 (xfreecam)", Command = "xfreecam",  Kind = CheatKind.Flip, Tip = "RedLoader 的自由镜头，已核对源码。" },
        new() { Group = "显示与镜头", Label = "切换叠加层",       Command = "toggleoverlay",     Kind = CheatKind.Flip },
        new() { Group = "显示与镜头", Label = "玩家状态叠加层",   Command = "toggleplayerstats", Kind = CheatKind.Flip },
    };
}
