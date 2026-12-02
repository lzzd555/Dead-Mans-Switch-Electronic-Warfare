using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Buildings;

/// <summary>
/// 封存舱（「弃子」开局里封存幽灵的容器）：原版休眠舱 + 骇入门禁。
///   - 舱门锁死：CanOpen 只在骇入后为真。原版「打开休眠舱」的右键入口（FloatMenuOptionProvider_OpenThing）
///     只认 IOpenable.CanOpen，锁住它就堵住了不骇入直接开舱的路；
///   - 骇入：由原版 CompHackable 负责——右键「骇入」、骇入按钮、进度条与骇入速度全是原版流程，完成时回调
///     IHackable.OnHacked；
///   - 开舱：先把舱内单位转为玩家阵营并回满能量，再走原版弹舱。弹出后的觉醒与进殖民者栏由现有链路接管
///     （CompEWIndependentAgent.TryWake / Patch_EWSetFaction_RegisterParity）。
/// 放空后的舱体就是一只普通休眠舱（可进入、可拆除），不再有特殊行为。
/// </summary>
public class Building_EWStasisCapsule : Building_CryptosleepCasket, IHackable
{
    private bool Hacked => this.TryGetComp<CompHackable>()?.IsHacked == true;

    /// <summary>骇入前不可打开。</summary>
    public override bool CanOpen => Hacked && base.CanOpen;

    /// <summary>
    /// 把 pawn 封进舱里并让内容对玩家可见（剧本里玩家本来就知道舱里封着什么）。
    /// 原版对非玩家阵营的容器默认显示「未知」。
    /// </summary>
    public void Seal(Pawn pawn)
    {
        if (pawn == null || HasAnyContents)
        {
            return;
        }

        if (!TryAcceptThing(pawn, allowSpecialEffects: false))
        {
            Log.Warning($"[DMS-EW] stasis capsule could not accept {pawn.LabelShort}.");
            return;
        }

        contentsKnown = true;
    }

    public void OnLockedOut(Pawn pawn)
    {
    }

    public void OnHacked(Pawn hacker)
    {
        ReleaseOccupant();
    }

    private void ReleaseOccupant()
    {
        if (!HasAnyContents)
        {
            return;
        }

        var released = new List<Pawn>();
        foreach (Thing item in innerContainer)
        {
            if (item is Pawn pawn && !pawn.Dead)
            {
                // 先转阵营再弹出：弹出时的 SpawnSetup 走玩家阵营的现有链路（觉醒、殖民者化登记）。
                if (pawn.Faction != Faction.OfPlayer)
                {
                    pawn.SetFaction(Faction.OfPlayer);
                }

                // 封存期间不耗能，这里也不保证存档前的能量水平；放出来时给满，免得一落地就趴窝。
                if (pawn.needs?.energy != null)
                {
                    pawn.needs.energy.CurLevel = pawn.needs.energy.MaxLevel;
                }

                released.Add(pawn);
            }
        }

        base.Open();

        foreach (Pawn pawn in released)
        {
            ElectronicWarfareMod.Log($"stasis capsule: released {pawn.LabelShort} (faction {pawn.Faction?.ToStringSafe() ?? "none"}, downed={pawn.Downed})");
            Messages.Message("DMS.EW.StasisReleased".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
