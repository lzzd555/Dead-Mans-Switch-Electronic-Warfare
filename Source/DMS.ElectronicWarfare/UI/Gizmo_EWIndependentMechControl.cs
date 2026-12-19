using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Comps;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Gizmos;

/// <summary>
/// 独立作战单元（无监管幽灵）的紧凑型控制 Gizmo（38×75）：
/// 上半为「设置充电阈值」，下半为「自身工作模式切换」（Work / Recharge / SelfShutdown 等，
/// 排除无意义的 Escort）。复刻原版 MechanitorControlGroupGizmo 与 Fortified OverseerMechGizmo 交互。
/// </summary>
public class Gizmo_EWIndependentMechControl : Gizmo
{
    private const int InRectPadding = 6;
    private const int IconButtonSize = 26;
    private const float GizmoWidth = 38f;
    private const float GizmoHeight = 75f;

    private static readonly CachedTexture PowerIcon = new CachedTexture("UI/Icons/MechRechargeSettings");

    private readonly CompEWIndependentAgent agent;

    public override bool Visible => Find.Selector.SelectedPawns.Count == 1;

    public override float Order => -90f;

    public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions => GetWorkModeOptions(agent);

    public Gizmo_EWIndependentMechControl(CompEWIndependentAgent agent)
    {
        this.agent = agent;
        Order = -90f;
    }

    public override float GetWidth(float maxWidth) => GizmoWidth;

    public override bool GroupsWith(Gizmo other) => false;

    public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
    {
        var rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), GizmoHeight);
        var inner = rect.ContractedBy(InRectPadding);
        Widgets.DrawWindowBackground(rect);

        var powerRect = new Rect(inner.x, inner.y, IconButtonSize, IconButtonSize);
        Widgets.DrawTextureFitted(powerRect, PowerIcon.Texture, 1f);
        if (!disabled && Mouse.IsOver(powerRect))
        {
            Widgets.DrawHighlight(powerRect);
            if (Widgets.ButtonInvisible(powerRect))
            {
                Find.WindowStack.Add(new Dialog_EWMechRechargeSettings(agent));
            }
            if (Find.WindowStack.FloatMenu == null)
            {
                var tip = "MechRechargeSettingsTitle".Translate().Colorize(ColoredText.TipSectionTitleColor)
                    + "\n" + $"{agent.RechargeThresholds.min:P0} - {agent.RechargeThresholds.max:P0}";
                TooltipHandler.TipRegion(powerRect, new TipSignal(tip));
            }
        }

        var mode = agent.SelfWorkMode;
        var modeRect = new Rect(inner.x, inner.yMax - IconButtonSize, IconButtonSize, IconButtonSize);
        Widgets.DrawTextureFitted(modeRect, mode.uiIcon, 1f);
        if (!disabled && Mouse.IsOver(modeRect))
        {
            Widgets.DrawHighlight(modeRect);
            if (Widgets.ButtonInvisible(modeRect))
            {
                Find.WindowStack.Add(new FloatMenu(GetWorkModeOptions(agent).ToList()));
            }
            if (Find.WindowStack.FloatMenu == null)
            {
                var tip = ("CurrentMechWorkMode".Translate() + ": " + mode.LabelCap).Colorize(ColoredText.TipSectionTitleColor)
                    + "\n" + mode.description + "\n\n" + "ClickToChangeWorkMode".Translate();
                TooltipHandler.TipRegion(modeRect, new TipSignal(tip));
            }
        }

        return new GizmoResult(GizmoState.Clear);
    }

    public static IEnumerable<FloatMenuOption> GetWorkModeOptions(CompEWIndependentAgent agent)
    {
        foreach (var def in DefDatabase<MechWorkModeDef>.AllDefsListForReading.OrderBy(d => d.uiOrder))
        {
            if (def == null || def == MechWorkModeDefOf.Escort)
            {
                continue;
            }
            var wmLocal = def;
            var option = new FloatMenuOption(
                wmLocal.LabelCap,
                () => agent.SelfWorkMode = wmLocal,
                wmLocal.uiIcon,
                Color.white);
            option.tooltip = new TipSignal(wmLocal.description, wmLocal.index ^ 0xDFE8661);
            yield return option;
        }
    }
}

/// <summary>独立作战单元的充电阈值设置窗口（复用原版 Biotech 文案与滑块样式）。</summary>
public class Dialog_EWMechRechargeSettings : Window
{
    private const float HeaderHeight = 30f;
    private const float SliderHeight = 30f;

    private readonly CompEWIndependentAgent agent;
    private readonly string title;
    private readonly string text;
    private FloatRange range;

    public override Vector2 InitialSize => new Vector2(450f, 300f);

    public Dialog_EWMechRechargeSettings(CompEWIndependentAgent agent)
    {
        this.agent = agent;
        range = agent.RechargeThresholds;
        title = "MechRechargeSettingsTitle".Translate();
        text = "MechRechargeSettingsExplanation".Translate();
        forcePause = true;
        closeOnClickedOutside = true;
    }

    public override void DoWindowContents(Rect inRect)
    {
        var y = inRect.y;
        var headerRect = new Rect(inRect.x, y, inRect.width, HeaderHeight);
        Text.Font = GameFont.Medium;
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(headerRect, title);
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = GameFont.Small;
        y += headerRect.height + 17f;

        var descRect = new Rect(inRect.x, y, inRect.width, Text.CalcHeight(text, inRect.width));
        Text.Anchor = TextAnchor.MiddleLeft;
        Text.Font = GameFont.Small;
        Widgets.Label(descRect, text);
        Text.Anchor = TextAnchor.UpperLeft;
        y += descRect.height + 17f;

        var sliderRect = new Rect(inRect.x, y, inRect.width, SliderHeight);
        Widgets.FloatRange(sliderRect, GetHashCode(), ref range, 0f, 1f, null, ToStringStyle.PercentZero, 0.05f, GameFont.Small, Color.white);
        range.min = GenMath.RoundTo(range.min, 0.01f);
        range.max = GenMath.RoundTo(range.max, 0.01f);

        var buttonY = inRect.yMax - CloseButSize.y;
        if (Widgets.ButtonText(new Rect(inRect.x, buttonY, CloseButSize.x, CloseButSize.y), "CancelButton".Translate()))
        {
            Close();
        }
        if (Widgets.ButtonText(new Rect(inRect.x + inRect.width / 2f - CloseButSize.x / 2f, buttonY, CloseButSize.x, CloseButSize.y), "Reset".Translate()))
        {
            range = MechanitorControlGroup.DefaultMechRechargeThresholds;
        }
        if (Widgets.ButtonText(new Rect(inRect.xMax - CloseButSize.x, buttonY, CloseButSize.x, CloseButSize.y), "OK".Translate()))
        {
            agent.RechargeThresholds = range;
            Close();
        }
    }
}
