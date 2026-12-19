using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.UpdateNotes;

/// <summary>游戏内版本更新说明对话框：支持多版本侧边栏浏览、自动弹出开关与打开创意工坊页面。</summary>
public class Dialog_EWUpdateNotes : Window
{
    private const float HeaderHeight = 62f;
    private const float FooterHeight = 74f;
    private const float SidebarWidth = 165f;
    private const float PanelGap = 12f;
    private const float PanelPadding = 12f;
    private const float RowHeight = 32f;
    private const float ButtonHeight = 35f;

    private readonly bool openedAutomatically;
    private readonly List<EWUpdateNoteDef> notes;
    private readonly string currentVersion;
    private readonly bool isWorkshop;
    private readonly bool exactCurrentMatch;

    private EWUpdateNoteDef selectedNote;
    private Vector2 listScrollPos;
    private Vector2 bodyScrollPos;

    public override Vector2 InitialSize => new Vector2(740f, 560f);

    public Dialog_EWUpdateNotes(bool openedAutomatically = false)
    {
        this.openedAutomatically = openedAutomatically;
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
        closeOnClickedOutside = false;
        draggable = true;
        onlyOneOfTypeAllowed = true;

        notes = EWUpdateNotesUtility.GetAllNotesOrdered();
        currentVersion = EWUpdateNotesUtility.GetCurrentVersion();
        isWorkshop = EWUpdateNotesUtility.IsWorkshopInstall();
        selectedNote = EWUpdateNotesUtility.GetNoteForCurrentVersion(out exactCurrentMatch);
    }

    public override void PreClose()
    {
        base.PreClose();
        ElectronicWarfareMod.Instance?.WriteSettings();
    }

    public override void DoWindowContents(Rect inRect)
    {
        var prevFont = Text.Font;
        var prevAnchor = Text.Anchor;
        var prevColor = GUI.color;
        try
        {
            DrawHeader(inRect);

            float bodyTop = inRect.y + HeaderHeight + 6f;
            float bodyHeight = Mathf.Max(0f, inRect.height - HeaderHeight - FooterHeight - 12f);
            var bodyRect = new Rect(inRect.x, bodyTop, inRect.width, bodyHeight);
            DrawBody(bodyRect);

            var footerRect = new Rect(inRect.x, inRect.yMax - FooterHeight, inRect.width, FooterHeight);
            DrawFooter(footerRect);
        }
        finally
        {
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
            GUI.color = prevColor;
        }
    }

    private void DrawHeader(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = Color.white;
        Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 32f), "DMS.EW.UpdateNotesTitle".Translate());

        Text.Font = GameFont.Small;
        GUI.color = Color.gray;
        string sourceLabel = (isWorkshop
            ? "DMS.EW.UpdateNotesSourceWorkshop"
            : "DMS.EW.UpdateNotesSourceLocal").Translate();
        Widgets.Label(
            new Rect(inRect.x, inRect.y + 32f, inRect.width, 24f),
            "DMS.EW.UpdateNotesCurrentVersion".Translate(currentVersion, sourceLabel));

        GUI.color = Color.white;
        Widgets.DrawLineHorizontal(inRect.x, inRect.y + HeaderHeight - 2f, inRect.width);
    }

    private void DrawBody(Rect bodyRect)
    {
        if (notes == null || notes.Count == 0)
        {
            Widgets.DrawMenuSection(bodyRect);
            var inner = bodyRect.ContractedBy(PanelPadding);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Color.gray;
            Widgets.Label(inner, "DMS.EW.UpdateNotesEmpty".Translate());
            return;
        }

        if (selectedNote == null)
        {
            selectedNote = notes[0];
        }

        if (notes.Count > 1)
        {
            var sidebarRect = new Rect(bodyRect.x, bodyRect.y, SidebarWidth, bodyRect.height);
            DrawVersionList(sidebarRect);

            var detailRect = new Rect(
                sidebarRect.xMax + PanelGap,
                bodyRect.y,
                Mathf.Max(0f, bodyRect.width - SidebarWidth - PanelGap),
                bodyRect.height);
            DrawNoteDetail(detailRect, selectedNote);
        }
        else
        {
            DrawNoteDetail(bodyRect, selectedNote);
        }
    }

    private void DrawVersionList(Rect sidebarRect)
    {
        Widgets.DrawMenuSection(sidebarRect);
        var outRect = sidebarRect.ContractedBy(4f);
        float viewHeight = Mathf.Max(outRect.height, notes.Count * RowHeight);
        float viewWidth = viewHeight > outRect.height ? outRect.width - 16f : outRect.width;
        var viewRect = new Rect(0f, 0f, viewWidth, viewHeight);

        Widgets.BeginScrollView(outRect, ref listScrollPos, viewRect);
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            for (int i = 0; i < notes.Count; i++)
            {
                var note = notes[i];
                var rowRect = new Rect(0f, i * RowHeight, viewWidth, RowHeight);
                bool isSelected = note == selectedNote;
                if (isSelected)
                {
                    Widgets.DrawHighlightSelected(rowRect);
                }
                else
                {
                    Widgets.DrawHighlightIfMouseover(rowRect);
                }

                bool isCurrent = string.Equals(
                    note.version?.Trim(), currentVersion, StringComparison.OrdinalIgnoreCase);
                string rowLabel = isCurrent
                    ? $"v{note.version} {"DMS.EW.UpdateNotesCurrentTag".Translate()}"
                    : $"v{note.version}";
                GUI.color = isSelected ? Color.white : (isCurrent ? Color.white : Color.gray);
                Widgets.Label(rowRect.ContractedBy(8f, 0f), rowLabel);
                GUI.color = Color.white;

                if (Widgets.ButtonInvisible(rowRect) && !isSelected)
                {
                    selectedNote = note;
                    bodyScrollPos = Vector2.zero;
                }
            }
        }
        finally
        {
            Widgets.EndScrollView();
        }
    }

    private void DrawNoteDetail(Rect detailRect, EWUpdateNoteDef note)
    {
        Widgets.DrawMenuSection(detailRect);
        var inner = detailRect.ContractedBy(PanelPadding);
        float curY = inner.y;

        Text.Font = GameFont.Medium;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = Color.white;
        string title = !note.LabelCap.NullOrEmpty() ? note.LabelCap.Resolve() : $"v{note.version}";
        Widgets.Label(new Rect(inner.x, curY, inner.width, 30f), title);
        curY += 30f;

        Text.Font = GameFont.Tiny;
        GUI.color = Color.gray;
        string meta = $"v{note.version}";
        if (!note.releaseDate.NullOrEmpty())
        {
            meta += " · " + "DMS.EW.UpdateNotesReleaseDate".Translate(note.releaseDate);
        }
        Widgets.Label(new Rect(inner.x, curY, inner.width, 18f), meta);
        curY += 20f;

        if (!exactCurrentMatch && notes.Count > 0 && note == notes[0])
        {
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(1f, 0.85f, 0.4f);
            string fallbackText = "DMS.EW.UpdateNotesFallbackNotice".Translate(currentVersion, note.version);
            float noticeHeight = Text.CalcHeight(fallbackText, inner.width);
            Widgets.Label(new Rect(inner.x, curY, inner.width, noticeHeight), fallbackText);
            curY += noticeHeight + 4f;
        }

        GUI.color = Color.white;
        Widgets.DrawLineHorizontal(inner.x, curY + 2f, inner.width);
        curY += 10f;

        var scrollOut = new Rect(inner.x, curY, inner.width, Mathf.Max(0f, inner.yMax - curY));
        string bodyText = note.description ?? string.Empty;
        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.UpperLeft;
        float textWidth = scrollOut.width - 16f;
        float textHeight = Text.CalcHeight(bodyText, textWidth);
        var viewRect = new Rect(0f, 0f, textWidth, Mathf.Max(scrollOut.height, textHeight + 8f));

        Widgets.BeginScrollView(scrollOut, ref bodyScrollPos, viewRect);
        try
        {
            Widgets.Label(new Rect(0f, 0f, textWidth, textHeight + 4f), bodyText);
        }
        finally
        {
            Widgets.EndScrollView();
        }
    }

    private void DrawFooter(Rect footerRect)
    {
        Widgets.DrawLineHorizontal(footerRect.x, footerRect.y, footerRect.width);

        var settings = ElectronicWarfareMod.Settings;
        var checkboxRow = new Rect(footerRect.x, footerRect.y + 8f, footerRect.width, 26f);
        if (settings != null)
        {
            bool autoShow = settings.showUpdateNotesOnNewVersion;
            float checkboxWidth = openedAutomatically ? Mathf.Min(360f, checkboxRow.width * 0.55f) : checkboxRow.width;
            var cbRect = new Rect(checkboxRow.x, checkboxRow.y, checkboxWidth, checkboxRow.height);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = Color.white;
            Widgets.CheckboxLabeled(cbRect, "DMS.EW.UpdateNotesAutoShowCheckbox".Translate(), ref autoShow);
            TooltipHandler.TipRegion(cbRect, "DMS.EW.UpdateNotesAutoShowTooltip".Translate());
            if (autoShow != settings.showUpdateNotesOnNewVersion)
            {
                settings.showUpdateNotesOnNewVersion = autoShow;
                ElectronicWarfareMod.Instance?.WriteSettings();
            }

            if (openedAutomatically)
            {
                var hintRect = new Rect(cbRect.xMax + 8f, checkboxRow.y, checkboxRow.xMax - cbRect.xMax - 8f, checkboxRow.height);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleRight;
                GUI.color = Color.gray;
                Widgets.Label(hintRect, "DMS.EW.UpdateNotesFirstShowHint".Translate());
                GUI.color = Color.white;
            }
        }

        float buttonY = footerRect.yMax - ButtonHeight;
        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.MiddleCenter;
        if (Widgets.ButtonText(new Rect(footerRect.x, buttonY, 180f, ButtonHeight), "DMS.EW.UpdateNotesOpenWorkshop".Translate()))
        {
            SteamUtility.OpenUrl(EWUpdateNotesUtility.GetWorkshopUrl());
        }
        if (Widgets.ButtonText(new Rect(footerRect.xMax - 130f, buttonY, 130f, ButtonHeight), "DMS.EW.UpdateNotesClose".Translate()))
        {
            Close();
        }
    }
}
