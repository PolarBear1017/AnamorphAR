#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Phần D — 紅樓失竊案 (đợt D1): email mở đầu, thanh mục tiêu, danh sách địa điểm, panel debug vụ án.
/// Được Build() trong AnamorphARUIFlowBuilder.cs gọi; dùng chung các helper dựng UI ở file đó.
/// Biểu tượng: chỉ dùng lưới pixel / sprite có sẵn, không dùng emoji trong chữ.
/// </summary>
public static partial class AnamorphARUIFlowBuilder
{
    private static CaseLocationListSheet _caseList; // dựng trước các màn để thanh mục tiêu nối vào

    // Phong bì (A = Accent) — tiêu đề hộp thư.
    private static readonly string[] EnvelopePixels =
    {
        "AAAAAAAAAAAA",
        "AA........AA",
        "A.A......A.A",
        "A..A....A..A",
        "A...A..A...A",
        "A....AA....A",
        "A..........A",
        "A..........A",
        "AAAAAAAAAAAA",
    };

    // Phong bì nền Card — đặt trên avatar tròn Accent của người gửi.
    private static readonly string[] EnvelopeCardPixels =
    {
        "CCCCCCCCCC",
        "CC......CC",
        "C.C....C.C",
        "C..C..C..C",
        "C...CC...C",
        "C........C",
        "CCCCCCCCCC",
    };

    // Kính lúp (K = Ink) — số manh mối trên thanh mục tiêu.
    private static readonly string[] MagnifierPixels =
    {
        ".KKKK...",
        "K....K..",
        "K....K..",
        "K....K..",
        "K....K..",
        ".KKKK...",
        ".....KK.",
        "......KK",
    };

    // ---------- Dữ liệu ----------

    /// <summary>Tạo / lấy dữ liệu vụ án và kiểm tra; trả về số lỗi (in chi tiết ra Console).</summary>
    private static int PrepareCaseData(out CaseScenario scenario, out CampusSpots caseSpots)
    {
        (scenario, caseSpots) = CaseScenarioSeeder.EnsureAssets();
        return CaseScenarioEditor.Validate(scenario, log: true).Count;
    }

    // ---------- Email mở đầu ----------

    private static GameObject BuildCaseEmailScreen(Transform parent, AnamorphARUIFlow flow)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.CaseEmail);
        var screen = panel.AddComponent<CaseEmailScreen>();
        screen.flow = flow;

        // Thanh trên: phong bì pixel + "收件匣".
        var header = (RectTransform)CreateRect("Header", safe).transform;
        SetRect(header, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(-2 * Margin, 40));
        GameObject envelope = BuildPixelIcon(header, "Envelope", EnvelopePixels, 2.5f);
        var envelopeRect = (RectTransform)envelope.transform;
        envelopeRect.anchorMin = envelopeRect.anchorMax = new Vector2(0, 0.5f);
        envelopeRect.anchoredPosition = new Vector2(15, 0);
        TextMeshProUGUI inbox = UseBoldFont(AddText(header, "Title", K("caseInbox"), 22, FontStyles.Normal));
        Themed(inbox, ThemeToken.Ink);
        inbox.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(inbox.rectTransform);
        inbox.rectTransform.offsetMin = new Vector2(40, 0);

        // Thư (cuộn được): nhãn khẩn · tiêu đề · người gửi / người nhận / thời gian · nội dung.
        const float buttonArea = 32 + 60 + 14;
        RectTransform column = CreateScrollColumn(safe, 64, buttonArea, new RectOffset(20, 20, 4, 20), 12);
        screen.scroll = column.GetComponentInParent<ScrollRect>();
        RectTransform card = AddSectionCard(column, "Mail Card");
        card.GetComponent<VerticalLayoutGroup>().spacing = 12;

        // Hàng nhãn: 「緊急」 bên trái, thời gian ghim góc phải trên của thư (không lấy chỗ của tên người gửi).
        RectTransform tagRow = AddFixedRow(card, "Tag Row", 24);
        PillFit tag = AddLabelPill(tagRow, "Tag", K("case_email_tag"), ThemeToken.Warm, ThemeToken.OnWarm, 12, bold: true,
            padding: new Vector2(10, 3), radius: 8,
            anchor: new Vector2(0, 0.5f), pivot: new Vector2(0, 0.5f), position: Vector2.zero);
        screen.tagLabel = tag.text.GetComponent<LocalizedText>();

        TextMeshProUGUI time = AddText(tagRow, "Time", K("case_email_time"), 12, FontStyles.Normal);
        Themed(time, ThemeToken.Sub);
        time.alignment = TextAlignmentOptions.MidlineRight;
        time.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(time.rectTransform, new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, Vector2.zero);
        screen.time = time.GetComponent<LocalizedText>();

        // Tiêu đề: tối đa 2 dòng, xuống dòng cân bằng (BalancedWrap), 19 → 16 pt nếu vẫn quá 2 dòng.
        TextMeshProUGUI subject = UseBoldFont(AddColumnText(card, K("case_email_subject"), 19, ThemeToken.Ink));
        subject.lineSpacing = 4;
        var balance = subject.gameObject.AddComponent<BalancedWrap>();
        balance.maxLines = 2;
        balance.maxFontSize = 19;
        balance.minFontSize = 16;
        screen.subject = subject.GetComponent<LocalizedText>();

        AddDivider(card);

        // Người gửi: [avatar] [tên (đậm, được xuống dòng) / "收件者：臨時校園偵探"]. Layout tự co giãn:
        // tên dài thì đẩy dòng người nhận xuống, không đè chữ.
        GameObject senderRow = CreateRect("Sender Row", card);
        var rowLayout = senderRow.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 10;
        rowLayout.childAlignment = TextAnchor.UpperLeft;
        rowLayout.childControlWidth = rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;

        Image avatar = AddImage(senderRow.transform, "Avatar", _circle, ThemeToken.Accent);
        var avatarSize = avatar.gameObject.AddComponent<LayoutElement>();
        avatarSize.minWidth = avatarSize.preferredWidth = 40;
        avatarSize.minHeight = avatarSize.preferredHeight = 40;
        avatarSize.flexibleWidth = avatarSize.flexibleHeight = 0;
        BuildPixelIcon(avatar.transform, "Envelope", EnvelopeCardPixels, 2f);

        GameObject info = CreateRect("Info", senderRow.transform);
        var infoSize = info.AddComponent<LayoutElement>();
        infoSize.preferredWidth = 1;
        infoSize.flexibleWidth = 1;
        var infoLayout = info.AddComponent<VerticalLayoutGroup>();
        infoLayout.spacing = 3;
        infoLayout.padding = new RectOffset(0, 0, 1, 0);
        infoLayout.childAlignment = TextAnchor.UpperLeft;
        infoLayout.childControlWidth = infoLayout.childControlHeight = true;
        infoLayout.childForceExpandWidth = true;
        infoLayout.childForceExpandHeight = false;

        TextMeshProUGUI sender = UseBoldFont(AddColumnText(info.transform, K("case_email_sender"), 14, ThemeToken.Ink));
        sender.textWrappingMode = TextWrappingModes.Normal;
        sender.lineSpacing = 2;
        AddBalance(sender, 14);
        screen.sender = sender.GetComponent<LocalizedText>();

        // "收件者：" (Sub) + "臨時校園偵探" (Ink) liền nhau, cách 4 px; giá trị dài thì tự xuống dòng.
        GameObject toRow = CreateRect("To Row", info.transform);
        var toLayout = toRow.AddComponent<HorizontalLayoutGroup>();
        toLayout.spacing = 4;
        toLayout.childAlignment = TextAnchor.UpperLeft;
        toLayout.childControlWidth = toLayout.childControlHeight = true;
        toLayout.childForceExpandWidth = toLayout.childForceExpandHeight = false;

        TextMeshProUGUI toLabel = AddColumnText(toRow.transform, K("caseTo"), 12, ThemeToken.Sub);
        toLabel.textWrappingMode = TextWrappingModes.NoWrap;
        toLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 0;

        TextMeshProUGUI to = AddColumnText(toRow.transform, K("case_email_to"), 12, ThemeToken.Ink);
        to.textWrappingMode = TextWrappingModes.Normal;
        AddBalance(to, 12);
        // preferredWidth nhỏ: HorizontalLayoutGroup không bóp nhãn, giá trị chỉ lấy phần còn lại (flexible).
        var toSize = to.gameObject.AddComponent<LayoutElement>();
        toSize.preferredWidth = 1;
        toSize.flexibleWidth = 1;
        screen.to = to.GetComponent<LocalizedText>();

        AddDivider(card);

        TextMeshProUGUI body = AddColumnText(card, K("case_email_body"), 15, ThemeToken.Ink);
        body.lineSpacing = 8;
        screen.body = body.GetComponent<LocalizedText>();

        // Nút chính: 「開始調查」 (lần đầu) / 「返回」 (mở lại).
        GameObject buttons = CreateButtonGroup(safe);
        Button primary = AddButton(buttons.transform, Primary(K("caseStart"), screen.OnPrimary, height: 60));
        screen.primaryLabel = primary.GetComponentInChildren<LocalizedText>(true);
        return panel;
    }

    /// <summary>Xuống dòng cân bằng, giữ nguyên cỡ chữ (chỉ tránh 1–2 chữ rơi một mình xuống dòng cuối).</summary>
    private static void AddBalance(TextMeshProUGUI text, float size)
    {
        var balance = text.gameObject.AddComponent<BalancedWrap>();
        balance.maxLines = 99;
        balance.maxFontSize = balance.minFontSize = size;
    }

    /// <summary>Đường kẻ ngang 1 px màu Line trong cột.</summary>
    private static void AddDivider(Transform column)
    {
        RectTransform row = AddFixedRow(column, "Divider", 1);
        Stretch(AddImage(row, "Line", null, ThemeToken.Line).rectTransform);
    }

    // ---------- Thanh mục tiêu ----------

    /// <summary>
    /// Thanh mục tiêu: chấm Warm · "目前目標" + mục tiêu hiện tại · kính lúp + "đã có/tổng" manh mối.
    /// Chạm → danh sách địa điểm. Vị trí do nơi gọi đặt (RectTransform trả về).
    /// </summary>
    private static ObjectiveStrip BuildObjectiveStrip(Transform parent, string name)
    {
        (Image border, Image fill) = Outlined(parent, name, ThemeToken.Line, ThemeToken.Card, 14, 1.5f);
        border.raycastTarget = true;
        var button = border.gameObject.AddComponent<Button>();
        SetupButtonColors(button, border);
        var strip = border.gameObject.AddComponent<ObjectiveStrip>();
        UnityEventTools.AddPersistentListener(button.onClick, strip.OnTapped); // thu nhỏ → mở rộng; đầy đủ → danh sách
        strip.locationList = _caseList;

        Image dot = AddImage(fill.transform, "Dot", _circle, ThemeToken.Warm);
        SetRect(dot.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14, 0), new Vector2(8, 8));

        var textColumn = (RectTransform)CreateRect("Text", fill.transform).transform;
        Stretch(textColumn);
        textColumn.offsetMin = new Vector2(26, 0);
        textColumn.offsetMax = new Vector2(-80, 0);
        textColumn.gameObject.AddComponent<RectMask2D>(); // khi thanh co lại, chữ bị cắt trong cột thay vì tràn
        var textGroup = textColumn.gameObject.AddComponent<CanvasGroup>();
        textGroup.blocksRaycasts = false;
        textGroup.interactable = false;
        strip.textGroup = textGroup;

        TextMeshProUGUI caption = AddText(textColumn, "Caption", K("caseObjective"), 10, FontStyles.Normal);
        Themed(caption, ThemeToken.Sub);
        caption.alignment = TextAlignmentOptions.TopLeft;
        caption.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(caption.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -5), new Vector2(0, 14));

        TextMeshProUGUI objective = UseBoldFont(AddText(textColumn, "Objective", K("obj_redhouse"), 14, FontStyles.Normal));
        Themed(objective, ThemeToken.Ink);
        objective.alignment = TextAlignmentOptions.MidlineLeft;
        objective.textWrappingMode = TextWrappingModes.NoWrap;
        objective.overflowMode = TextOverflowModes.Ellipsis;
        SetRect(objective.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 5), new Vector2(0, 22));
        EnableAutoSize(objective, 10, 14);

        // Số manh mối: viên thuốc Pale, kính lúp pixel bên trái, chữ Noto Bold. Rộng theo chữ; phần chữ mục tiêu co lại nhường chỗ.
        Image pill = AddRoundedImage(fill.transform, "Clue Count", ThemeToken.Pale, 10);
        SetRect(pill.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(64, 26));
        GameObject glass = BuildPixelIcon(pill.transform, "Magnifier", MagnifierPixels, 1.5f);
        var glassRect = (RectTransform)glass.transform;
        glassRect.anchorMin = glassRect.anchorMax = new Vector2(0, 0.5f);
        glassRect.anchoredPosition = new Vector2(8 + 6, 0);
        TextMeshProUGUI count = AddDigitText(pill.transform, "Count", "0/0", 13);
        Themed(count, ThemeToken.Ink);
        count.alignment = TextAlignmentOptions.MidlineLeft;
        count.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(count.rectTransform);
        count.rectTransform.offsetMin = new Vector2(8 + 12 + 4, 0);
        count.rectTransform.offsetMax = new Vector2(-8, 0);
        var fit = pill.gameObject.AddComponent<PillFit>();
        fit.text = count;
        fit.padding = new Vector2(16, 0); // (24 trái + 8 phải) / 2
        fit.fitHeight = false;
        fit.shrinkNeighbor = textColumn;
        fit.neighborGap = 8;
        fit.Fit();

        strip.objectiveText = objective.GetComponent<LocalizedText>();
        strip.clueCount = count;
        strip.clueCountFit = fit;
        return strip;
    }

    // ---------- Danh sách địa điểm ----------

    /// <summary>Sheet "調查地點" trên root (overlay Canvas riêng, nằm trên thanh dưới).</summary>
    private static CaseLocationListSheet BuildCaseLocationList(Transform root, AnamorphARUIFlow flow)
    {
        GameObject holder = CreateRect("Case Location List", root);
        Stretch((RectTransform)holder.transform);
        var sheet = holder.AddComponent<CaseLocationListSheet>();
        sheet.flow = flow;

        GameObject overlay = CreateRect("Sheet Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);
        var overlayCanvas = overlay.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 30;
        overlay.AddComponent<GraphicRaycaster>();

        Image scrim = AddImage(overlay.transform, "Scrim", null, ThemeToken.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        var scrimButton = scrim.gameObject.AddComponent<Button>();
        scrimButton.targetGraphic = scrim;
        scrimButton.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(scrimButton.onClick, sheet.Close);

        // SafeArea để tấm không chui xuống vùng home-indicator / tai thỏ khi xoay.
        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();

        Image body = AddRoundedImage(safe.transform, "Sheet", ThemeToken.Ink, 26);
        body.raycastTarget = true;
        RectTransform bodyRect = body.rectTransform;
        SetRect(bodyRect, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, -sheet.hiddenBottom), Vector2.zero);
        Image bodyFill = AddRoundedImage(bodyRect, "Fill", ThemeToken.Card, 24);
        bodyFill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch(bodyFill.rectTransform);
        bodyFill.rectTransform.offsetMax = new Vector2(0, -2);

        var layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 14, (int)(24 + sheet.hiddenBottom));
        layout.spacing = 12;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject handleRow = CreateRect("Handle Row", bodyRect);
        var handleLayout = handleRow.AddComponent<LayoutElement>();
        handleLayout.minHeight = handleLayout.preferredHeight = 5;
        Image handle = AddRoundedImage(handleRow.transform, "Handle", ThemeToken.Line, 2.5f);
        Centered(handle.rectTransform, Vector2.zero, new Vector2(40, 5));

        UseBoldFont(AddColumnText(bodyRect, K("caseListTitle"), 22, ThemeToken.Ink));

        GameObject rows = CreateRect("Rows", bodyRect);
        var rowsLayout = rows.AddComponent<VerticalLayoutGroup>();
        rowsLayout.spacing = 8;
        rowsLayout.childControlWidth = rowsLayout.childControlHeight = true;
        rowsLayout.childForceExpandWidth = true;
        rowsLayout.childForceExpandHeight = false;
        sheet.rowParent = (RectTransform)rows.transform;
        sheet.rowTemplate = BuildCaseLocationRow(rows.transform);

        // Hai nút ngang: 重看委託信 · 關閉.
        GameObject buttonRow = CreateRect("Buttons", bodyRect);
        var buttonLayout = buttonRow.AddComponent<HorizontalLayoutGroup>();
        buttonLayout.spacing = 10;
        buttonLayout.childControlWidth = buttonLayout.childControlHeight = true;
        buttonLayout.childForceExpandWidth = true;
        buttonLayout.childForceExpandHeight = false;
        AddSheetButton(buttonRow.transform, "Reopen Email Button", sheet.ReopenEmail, K("caseReopenEmail"));
        AddSheetButton(buttonRow.transform, "Close Button", sheet.Close, K("caseClose"));

        sheet.overlay = overlay;
        sheet.panel = bodyRect;
        overlay.SetActive(false);
        return sheet;
    }

    private static void AddSheetButton(Transform row, string name, UnityAction action, TextSpec text)
    {
        Button button = CreateRaisedButton(row, name, 48, SheetOutlineStyle, action, out RectTransform content);
        button.GetComponent<LayoutElement>().flexibleWidth = 1;
        TextMeshProUGUI label = UseBoldFont(AddText(content, "Label", text, 15, FontStyles.Normal));
        Themed(label, ThemeToken.Ink);
        Inset(label.rectTransform, 8);
        EnableAutoSize(label, 11, 15);
    }

    /// <summary>Hàng mẫu (ẩn): icon trạng thái · tên + dòng phụ · nhãn trạng thái bên phải.</summary>
    private static CaseLocationRow BuildCaseLocationRow(Transform parent)
    {
        (Image border, Image fill) = Outlined(parent, "Row Template", ThemeToken.Line, ThemeToken.Card, 14, 1.5f);
        var rowLayout = border.gameObject.AddComponent<LayoutElement>();
        rowLayout.minHeight = rowLayout.preferredHeight = 62;
        var row = border.gameObject.AddComponent<CaseLocationRow>();

        var icons = (RectTransform)CreateRect("Icon", fill.transform).transform;
        SetRect(icons, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(30, 30));

        var done = (RectTransform)CreateRect("Done", icons).transform;
        Stretch(done);
        Stretch(AddImage(done, "Disc", _circle, ThemeToken.Accent).rectTransform);
        Centered(AddImage(done, "Check", _iconCheck, ThemeToken.Card).rectTransform, Vector2.zero, new Vector2(16, 16));

        var open = (RectTransform)CreateRect("Open", icons).transform;
        Stretch(open);
        Stretch(AddImage(open, "Ring", _circle, ThemeToken.Warm).rectTransform);
        Inset(AddImage(open, "Fill", _circle, ThemeToken.Card).rectTransform, 3);
        Centered(AddImage(open, "Dot", _circle, ThemeToken.Warm).rectTransform, Vector2.zero, new Vector2(10, 10));

        var locked = (RectTransform)CreateRect("Locked", icons).transform;
        Stretch(locked);
        Stretch(AddImage(locked, "Fill", _circle, ThemeToken.Pale).rectTransform);
        Centered(AddImage(locked, "Lock", _iconLock, ThemeToken.Sub).rectTransform, Vector2.zero, new Vector2(14, 14));

        PillFit status = AddLabelPill(fill.transform, "Status", K("caseStateOpen"), ThemeToken.Pale, ThemeToken.Warm, 12, bold: true,
            padding: new Vector2(8, 2), radius: 8,
            anchor: new Vector2(1, 0.5f), pivot: new Vector2(1, 0.5f), position: new Vector2(-12, 0));

        var textColumn = (RectTransform)CreateRect("Text", fill.transform).transform;
        Stretch(textColumn);
        textColumn.offsetMin = new Vector2(54, 0);
        textColumn.offsetMax = new Vector2(-90, 0);
        status.shrinkNeighbor = textColumn;
        status.neighborGap = 8;

        TextMeshProUGUI name = UseBoldFont(AddText(textColumn, "Name", K("loc_redhouse"), 15, FontStyles.Normal));
        Themed(name, ThemeToken.Ink);
        name.alignment = TextAlignmentOptions.TopLeft;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
        SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -10), new Vector2(0, 20));
        EnableAutoSize(name, 11, 15);

        TextMeshProUGUI hint = AddText(textColumn, "Hint", K("loc_redhouse_desc"), 12, FontStyles.Normal);
        Themed(hint, ThemeToken.Sub);
        hint.alignment = TextAlignmentOptions.TopLeft;
        hint.textWrappingMode = TextWrappingModes.NoWrap;
        hint.overflowMode = TextOverflowModes.Ellipsis;
        SetRect(hint.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -33), new Vector2(0, 18));

        row.doneIcon = done.gameObject;
        row.openIcon = open.gameObject;
        row.lockedIcon = locked.gameObject;
        row.nameText = name.GetComponent<LocalizedText>();
        row.statusText = status.text.GetComponent<LocalizedText>();
        row.statusColor = status.text.GetComponent<ThemeColor>();
        row.hintText = hint.GetComponent<LocalizedText>();
        done.gameObject.SetActive(false);
        locked.gameObject.SetActive(false);
        return row;
    }

    // ---------- Cài đặt: thư uỷ thác + debug ----------

    /// <summary>Thẻ "委託信" (mở lại email) + thẻ debug vụ án (chỉ Editor / Development Build) trong cột Cài đặt.</summary>
    private static void AddCaseSettings(RectTransform column, AnamorphARUIFlow flow)
    {
        RectTransform caseCard = AddSectionCard(column, "Case Card");
        UseBoldFont(AddColumnText(caseCard, K("case_title"), 15, ThemeToken.Ink));
        CreateRaisedButton(caseCard, "Reopen Email Button", 44, SheetOutlineStyle, flow.ShowCaseEmail,
            out RectTransform reopenContent);
        TextMeshProUGUI reopenLabel = UseBoldFont(AddText(reopenContent, "Label", K("caseReopenEmail"), 15, FontStyles.Normal));
        Themed(reopenLabel, ThemeToken.Ink);
        Inset(reopenLabel.rectTransform, 8);
        EnableAutoSize(reopenLabel, 11, 15);

        RectTransform debugCard = AddSectionCard(column, "Case Debug Card");
        var debug = debugCard.parent.gameObject.AddComponent<CaseDebugPanel>();
        AddColumnText(debugCard, Lit("Case Debug (bản thử)"), 13, ThemeToken.Sub);
        var presets = new List<(string label, UnityAction action)>
        {
            ("Reset", debug.ApplyReset),
            ("Xong 紅樓", debug.ApplyRedHouseDone),
            ("Xong 3 địa điểm", debug.ApplyThreeLocationsDone),
            ("Có đủ manh mối", debug.ApplyAllCluesCollected),
            ("Đã đối chất", debug.ApplyConfrontationDone),
            ("Đã chỉ đúng thủ phạm", debug.ApplyAccusationCorrect),
        };
        foreach ((string label, UnityAction action) in presets)
            BuildDashedButton(debugCard, "Preset " + label, 40, action, Lit(label), out _);
        AddCaseDebugD2(debugCard, debug);
        AddCaseDebugD3(debugCard, debug);
    }
}
#endif
