#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Phần D — 紅樓失竊案, đợt D4: màn 指認, 結案報告 (chữ ký), màn kết (bản đồ kho báu · tin nhắn cảm ơn · thành tích),
/// hộp xác nhận 「從頭開始調查」, bộ đếm thời gian chơi, nút 指認 (sheet + HUD + sổ), nút báo cáo / kết (sổ), debug.
/// Được Build() gọi qua BuildCaseD4() ngay sau BuildCaseD3(). Chỉ THÊM con mới, không đổi tên / xoá con có sẵn
/// (override của TestScene_UI_Integration trỏ theo đường dẫn tên).
/// Thứ tự Canvas: thanh dưới (gốc 10) · sheet 30 · bảng mật mã 35 · 對質 / 指認 / 結案報告 36 · sổ tay khi chọn
/// chứng cứ 37 · màn kết 38 · hộp xác nhận 39 · thẻ manh mối + thông báo 40.
/// </summary>
public static partial class AnamorphARUIFlowBuilder
{
    private const int AccusationSortingOrder = 36;
    private const int ReportSortingOrder = 36;
    private const int EndingSortingOrder = 38;
    private const int ConfirmSortingOrder = 39;

    private static readonly Color AccCardBg = new Color(0.07f, 0.09f, 0.16f, 0.88f);
    private static readonly Color AccSelect = Hex("#F0B34A");
    private static readonly Color AccSub = new Color(0.97f, 0.95f, 0.91f, 0.75f);
    /// <summary>Màu dải tiêu đề phẳng (đặc, cùng tông TopBarBg của 對質).</summary>
    private static readonly Color HeaderBandBg = new Color(0.07f, 0.09f, 0.16f, 1f);
    /// <summary>Chiều cao dải tiêu đề 指認 tính từ mép trên safe area.</summary>
    private const float AccHeaderHeight = 60f;

    /// <summary>
    /// Dải nền đặc cho hàng tiêu đề: tràn hết bề ngang, kéo lên quá mép trên (phủ cả vùng tai thỏ), đáy ở
    /// <paramref name="height"/> dưới mép trên safe area, viền vàng mảnh ở đáy. Thêm trước hàng tiêu đề (vẽ bên dưới).
    /// </summary>
    private static Image AddHeaderBand(Transform safe, float height)
    {
        Image band = AddFixedImage(safe, "Header Band", null, HeaderBandBg);
        SetRect(band.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0), new Vector2(0, -height), new Vector2(80, height + 200));
        Image edge = AddFixedImage(band.transform, "Edge", null, new Color(SpeakerBg.r, SpeakerBg.g, SpeakerBg.b, 0.55f));
        SetRect(edge.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 2));
        return band;
    }
    private static readonly Color StampRed = Hex("#C0392B");
    private static readonly Color EndingBg = Hex("#17120C");
    private static readonly Color EndingText = Hex("#F3E2B8");
    private static readonly Color EndingWarm = Hex("#E0B062");

    // ======================================================================

    /// <summary>Dựng D4 và nối vào các phần đã có. Gọi sau BuildCaseD3.</summary>
    private static void BuildCaseD4(GameObject root, AnamorphARUIFlow flow, CaseScenario scenario, GameObject playPanel,
        GameObject campusPanel)
    {
        CaseD4SpriteGenerator.Generate();

        var controller = root.GetComponent<CaseUIController>();
        if (controller == null)
        {
            Debug.LogWarning("[Builder] Thiếu CaseUIController (D2) — bỏ qua D4.");
            return;
        }

        controller.accusation = BuildAccusation(root.transform, controller, controller.notebook);
        controller.report = BuildReport(root.transform, controller, scenario);
        controller.ending = BuildEnding(root.transform, controller, flow);
        controller.confirmDialog = BuildConfirmDialog(root.transform, controller, flow);
        root.AddComponent<CasePlayTimer>();

        AddSheetAccuseButton(campusPanel);
        AddHudAccuseButton(playPanel);
        if (controller.notebook != null)
            AddNotebookD4(controller.notebook);
        AddCaseSettingsD4(root, controller.confirmDialog);
    }

    private static TMP_FontAsset HandFont => _handFont != null ? _handFont : _boldFont;

    private static GameObject AddOverlayHolder(Transform root, string name, int sortingOrder)
    {
        GameObject holder = CreateRect(name, root);
        Stretch((RectTransform)holder.transform);
        var canvas = holder.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;
        holder.AddComponent<GraphicRaycaster>();
        return holder;
    }

    private static Button AddTapButton(Graphic graphic, UnityAction action)
    {
        graphic.raycastTarget = true;
        var button = graphic.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }

    private static TextMeshProUGUI FixedText(Transform parent, string name, TextSpec spec, float size, Color color, bool bold = false)
    {
        TextMeshProUGUI t = AddText(parent, name, spec, size, FontStyles.Normal);
        if (bold) UseBoldFont(t);
        t.color = color;
        return t;
    }

    // ---------- Màn 指認 ----------

    private static CaseAccusationScreen BuildAccusation(Transform root, CaseUIController controller, CaseNotebook notebook)
    {
        GameObject holder = AddOverlayHolder(root, "Case Accusation", AccusationSortingOrder);
        var screen = holder.AddComponent<CaseAccusationScreen>();
        screen.controller = controller;
        screen.notebook = notebook;

        GameObject overlay = CreateRect("Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);

        Image backdrop = AddFixedImage(overlay.transform, "Backdrop", null, Color.black, raycast: true);
        Stretch(backdrop.rectTransform);
        AddTapButton(backdrop, screen.OnDialogTapped);

        // Sân khấu (rung khi 「就是你！」): nền quảng trường + lớp tối + chân dung lớn (chỉ hiện khi có thoại).
        var stage = (RectTransform)CreateRect("Stage", overlay.transform).transform;
        Stretch(stage);
        Image bg = AddFixedImage(stage, "Background", CaseRealPortraits.PlazaDark, Color.white);
        Centered(bg.rectTransform, Vector2.zero, new Vector2(390, 844));
        var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = 96f / 200f;
        Image dim = AddFixedImage(stage, "Dim", null, new Color(0, 0, 0, 0.45f));
        Stretch(dim.rectTransform);
        Image portrait = AddFixedImage(stage, "Portrait", CaseRealPortraits.ChenPreview, Color.white);
        portrait.preserveAspect = true;
        SetRect(portrait.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0), new Vector2(0, -150), new Vector2(32 * 8, 36 * 8));
        portrait.gameObject.SetActive(false);

        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();
        Transform s = safe.transform;

        // Dải tiêu đề phẳng, đặc, tràn ngang và lên tới mép trên màn: nền (mây pixel) không lọt vào sau tiêu đề.
        AddHeaderBand(s, AccHeaderHeight);
        // Hàng trên: 「指認犯人」 cỡ rõ · viên bước 1/2 · viên 重看 · nút đóng (gọn, vừa chữ).
        Image top = AddFixedRounded(s, "Top Bar", Color.clear, 14);
        SetRect(top.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(-24, 48));
        TextMeshProUGUI title = FixedText(top.transform, "Title", K("acc_title"), 21, SpeakerBg, bold: true);
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(title.rectTransform);
        title.rectTransform.offsetMin = new Vector2(6, 0);
        title.rectTransform.offsetMax = new Vector2(-160, 0);
        EnableAutoSize(title, 15, 21);
        PillFit stepCounter = AddLabelPill(top.transform, "Step Counter", Lit("1/2"), ThemeToken.Pale, ThemeToken.Ink, 13, bold: true,
            padding: new Vector2(10, 3), radius: 8, anchor: new Vector2(1, 0.5f), pivot: new Vector2(1, 0.5f), position: new Vector2(-50, 0));
        PillFit replay = AddLabelPill(top.transform, "Replay Tag", K("confront_replay_tag"), ThemeToken.Pale, ThemeToken.Ink, 11, bold: true,
            padding: new Vector2(8, 2), radius: 6, anchor: new Vector2(1, 0.5f), pivot: new Vector2(1, 0.5f), position: new Vector2(-104, 0));
        replay.gameObject.SetActive(false);
        Button close = AddFixedArrowlessClose(top.transform, screen.Close);
        SetRect((RectTransform)close.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(40, 40));

        // Lớp tối dưới tiêu đề bước + gợi ý: mây / mái nhà của nền không lẫn vào chữ.
        Image stepShade = AddFixedImage(s, "Step Shade", null, new Color(HeaderBandBg.r, HeaderBandBg.g, HeaderBandBg.b, 0.72f));
        SetRect(stepShade.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -AccHeaderHeight), new Vector2(80, 80));
        stepShade.raycastTarget = false;
        // Tiêu đề bước (vd 「第一步：選出犯人」) + dòng gợi ý: ngay dưới dải tiêu đề, trên nền đã làm tối.
        TextMeshProUGUI stepTitle = FixedText(s, "Step Title", K("acc_step1"), 19, DialogText, bold: true);
        stepTitle.alignment = TextAlignmentOptions.TopLeft;
        stepTitle.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(stepTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -(AccHeaderHeight + 8)), new Vector2(-40, 26));
        EnableAutoSize(stepTitle, 14, 19);
        Object.DestroyImmediate(stepTitle.GetComponent<LocalizedText>());

        TextMeshProUGUI hint = FixedText(s, "Step Hint", Lit(""), 14, AccSub);
        hint.alignment = TextAlignmentOptions.TopLeft;
        hint.textWrappingMode = TextWrappingModes.Normal;
        SetRect(hint.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -(AccHeaderHeight + 36)), new Vector2(-40, 40));
        EnableAutoSize(hint, 10, 14);

        // Bước 1: cột thẻ nghi phạm + 「下一步」.
        var step1 = (RectTransform)CreateRect("Step 1", s).transform;
        Stretch(step1);
        var cards = (RectTransform)CreateRect("Cards", step1).transform;
        Stretch(cards);
        cards.offsetMin = new Vector2(16, 100);
        cards.offsetMax = new Vector2(-16, -146);
        var cardLayout = AddColumnLayout(cards.gameObject, new RectOffset(4, 4, 4, 4), 12);
        cardLayout.childAlignment = TextAnchor.UpperCenter;
        AccuseSuspectCard cardTemplate = BuildAccuseCard(cards);
        Button next = CreateRaisedButton(step1, "Next Button", 56, PrimaryStyle, screen.Next, out RectTransform nextContent);
        SetRect((RectTransform)next.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(-48, 56));
        TextMeshProUGUI nextLabel = UseBoldFont(AddText(nextContent, "Label", K("acc_next"), 18, FontStyles.Normal));
        Themed(nextLabel, ThemeToken.BtnFg);
        Inset(nextLabel.rectTransform, 10);
        EnableAutoSize(nextLabel, 12, 18);

        // Bước 2: nghi phạm đã chọn + ô chứng cứ + 「上一步」 · 「指認！」.
        var step2 = (RectTransform)CreateRect("Step 2", s).transform;
        Stretch(step2);
        Image chosenCard = AddFixedRounded(step2, "Chosen", AccCardBg, 14);
        SetRect(chosenCard.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(-40, 104));
        (Image chosenPortrait, _) = AddPortraitFrame(chosenCard.transform, new Vector2(12, 0), new Vector2(76, 88));
        TextMeshProUGUI chosenName = FixedText(chosenCard.transform, "Name", Lit("陳學長"), 24, DialogText, bold: true);
        chosenName.alignment = TextAlignmentOptions.MidlineLeft;
        chosenName.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(chosenName.rectTransform);
        chosenName.rectTransform.offsetMin = new Vector2(104, 0);
        chosenName.rectTransform.offsetMax = new Vector2(-12, 0);
        EnableAutoSize(chosenName, 15, 24);

        var slots = (RectTransform)CreateRect("Slots", step2).transform;
        SetRect(slots, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -270), new Vector2(-24, 140));
        var slotLayout = slots.gameObject.AddComponent<HorizontalLayoutGroup>();
        slotLayout.spacing = 10;
        slotLayout.childAlignment = TextAnchor.MiddleCenter;
        slotLayout.childControlWidth = slotLayout.childControlHeight = false;
        slotLayout.childForceExpandWidth = slotLayout.childForceExpandHeight = false;
        AccuseEvidenceSlot slotTemplate = BuildAccuseSlot(slots);

        var step2Buttons = (RectTransform)CreateRect("Buttons", step2).transform;
        SetRect(step2Buttons, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(-48, 56));
        var rowLayout = step2Buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 12;
        rowLayout.childControlWidth = rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = true;
        Button back = CreateRaisedButton(step2Buttons, "Back Button", 56, SheetOutlineStyle, screen.Back, out RectTransform backContent);
        back.GetComponent<LayoutElement>().flexibleWidth = 1;
        TextMeshProUGUI backLabel = UseBoldFont(AddText(backContent, "Label", K("acc_back"), 17, FontStyles.Normal));
        Themed(backLabel, ThemeToken.Ink);
        Inset(backLabel.rectTransform, 8);
        EnableAutoSize(backLabel, 11, 17);
        Button submit = CreateRaisedButton(step2Buttons, "Submit Button", 56, PrimaryStyle, screen.Submit, out RectTransform submitContent);
        submit.GetComponent<LayoutElement>().flexibleWidth = 1.6f;
        TextMeshProUGUI submitLabel = UseBoldFont(AddText(submitContent, "Label", K("acc_submit"), 18, FontStyles.Normal));
        Themed(submitLabel, ThemeToken.BtnFg);
        Inset(submitLabel.rectTransform, 8);
        EnableAutoSize(submitLabel, 12, 18);
        step2.gameObject.SetActive(false);

        // Hộp thoại (thú nhận / phản bác).
        GameObject dialogRoot = CreateRect("Dialog", s);
        Stretch((RectTransform)dialogRoot.transform);
        BuildDialogBox(dialogRoot.transform, screen.OnDialogTapped, 60f, out TextMeshProUGUI dialogText, out GameObject mark,
            out GameObject tag, out TextMeshProUGUI speaker, out PillFit speakerFit);
        dialogRoot.SetActive(false);

        // 「就是你！」
        GameObject flash = AddFixedImage(overlay.transform, "Flash", null, new Color(1, 1, 1, 0.85f)).gameObject;
        Stretch((RectTransform)flash.transform);
        flash.SetActive(false);
        var burst = (RectTransform)CreateRect("Burst", overlay.transform).transform;
        Centered(burst, new Vector2(0, 110), new Vector2(340, 140));
        var burstGroup = burst.gameObject.AddComponent<CanvasGroup>();
        burstGroup.blocksRaycasts = false;
        foreach ((float angle, Vector2 size, Color color) in new[]
                 {
                     (-12f, new Vector2(300, 96), ObjectionDark), (7f, new Vector2(326, 104), ObjectionRed), (-3f, new Vector2(292, 88), ObjectionRed),
                 })
        {
            Image b = AddFixedImage(burst, "Burst", null, color);
            Centered(b.rectTransform, Vector2.zero, size);
            b.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        }
        TextMeshProUGUI burstShadow = FixedText(burst, "Shadow", K("acc_itwasyou"), 54, ObjectionDark, bold: true);
        burstShadow.textWrappingMode = TextWrappingModes.NoWrap;
        Centered(burstShadow.rectTransform, new Vector2(4, -5), new Vector2(320, 110));
        EnableAutoSize(burstShadow, 26, 54);
        TextMeshProUGUI burstText = FixedText(burst, "Text", K("acc_itwasyou"), 54, Color.white, bold: true);
        burstText.textWrappingMode = TextWrappingModes.NoWrap;
        Centered(burstText.rectTransform, Vector2.zero, new Vector2(320, 110));
        EnableAutoSize(burstText, 26, 54);
        burst.gameObject.SetActive(false);

        // Thẻ kết quả (giấy sổ tay).
        GameObject result = BuildAccuseResult(s, screen, out TextMeshProUGUI resultBody, out TextMeshProUGUI resultNext,
            out GameObject resultReport);

        screen.overlay = overlay;
        screen.stage = stage;
        screen.closeButton = close.gameObject;
        screen.replayTag = replay;
        screen.stepCounter = stepCounter;
        screen.background = bg;
        screen.backgroundLight = CaseRealPortraits.PlazaLight;
        screen.backgroundDark = CaseRealPortraits.PlazaDark;
        screen.stepTitle = stepTitle;
        screen.stepHint = hint;
        screen.stepShade = stepShade.gameObject;
        screen.step1 = step1.gameObject;
        screen.cardParent = cards;
        screen.cardTemplate = cardTemplate;
        screen.nextButton = next;
        screen.step2 = step2.gameObject;
        screen.chosenPortrait = chosenPortrait;
        screen.chosenName = chosenName;
        screen.slotParent = slots;
        screen.slotTemplate = slotTemplate;
        screen.backButton = back;
        screen.submitButton = submit;
        screen.dialogRoot = dialogRoot;
        screen.portrait = portrait;
        screen.portraitRect = portrait.rectTransform;
        AddPortraitFit(portrait, (RectTransform)dialogRoot.transform.Find("Dialog Box"), top.rectTransform);
        screen.speakerTag = tag;
        screen.speakerName = speaker;
        screen.speakerFit = speakerFit;
        screen.dialogText = dialogText;
        screen.continueMark = mark;
        screen.burst = burst;
        screen.burstText = burstText;
        screen.burstGroup = burstGroup;
        screen.flash = flash;
        screen.resultCard = result;
        screen.resultBody = resultBody;
        screen.resultNext = resultNext;
        screen.resultReportButton = resultReport;
        overlay.SetActive(false);
        return screen;
    }

    /// <summary>
    /// Chân dung lớn của 對質 / 指認: đúng tỉ lệ sprite, đáy chạm mép trên hộp thoại, không quá dưới thanh tiêu đề
    /// (PortraitStageFit tính lại khi bố cục đổi). Gắn lên object "Portrait" có sẵn, không đổi tên.
    /// </summary>
    private static void AddPortraitFit(Image portrait, RectTransform dialogBox, RectTransform topLimit)
    {
        var fit = portrait.gameObject.AddComponent<PortraitStageFit>();
        fit.dialogBox = dialogBox;
        fit.topLimit = topLimit;
        portrait.preserveAspect = true;
    }

    /// <summary>Khung chân dung pixel (portrait_frame 9-slice) + chân dung + hình tạm. Trả về (chân dung, hình tạm).</summary>
    private static (Image portrait, GameObject placeholder) AddPortraitFrame(Transform parent, Vector2 leftCenterPos, Vector2 size)
    {
        Image back = AddFixedImage(parent, "Portrait Back", null, Hex("#2A3044"));
        SetRect(back.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), leftCenterPos, size);
        Image portrait = AddFixedImage(back.transform, "Portrait", null, Color.white);
        portrait.preserveAspect = true;
        Inset(portrait.rectTransform, 5);
        GameObject placeholder = BuildPixelIconColors(back.transform, "Placeholder", PortraitPixels, size.x * 0.08f, PortraitColors);
        placeholder.SetActive(false);
        Image frame = AddFixedImage(back.transform, "Frame", CaseD4SpriteGenerator.Load(CaseD4SpriteGenerator.PortraitFramePath), Color.white);
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = 0.25f; // viền 5 px ảnh → 20 px UI
        Stretch(frame.rectTransform);
        return (portrait, placeholder);
    }

    private static AccuseSuspectCard BuildAccuseCard(Transform column)
    {
        Image card = AddFixedRounded(column, "Card Template", AccCardBg, 14);
        card.raycastTarget = true;
        var layout = card.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = 112;
        var c = card.gameObject.AddComponent<AccuseSuspectCard>();
        c.button = card.gameObject.AddComponent<Button>();
        SetupButtonColors(c.button, card);

        Image selected = AddFixedRounded(card.transform, "Selected", AccSelect, 16);
        Stretch(selected.rectTransform);
        selected.rectTransform.offsetMin = new Vector2(-3, -3);
        selected.rectTransform.offsetMax = new Vector2(3, 3);
        selected.transform.SetAsFirstSibling();
        // Viền chọn: tấm Warm lớn hơn thẻ 3 px + lòng cùng màu thẻ phủ lên (vẽ trước mọi con khác của thẻ).
        Image inner = AddFixedRounded(selected.transform, "Inner", AccCardBg, 14);
        Inset(inner.rectTransform, 3);
        selected.gameObject.SetActive(false);

        (Image portrait, GameObject placeholder) = AddPortraitFrame(card.transform, new Vector2(12, 0), new Vector2(76, 88));
        TextMeshProUGUI name = FixedText(card.transform, "Name", Lit("陳學長"), 21, DialogText, bold: true);
        name.alignment = TextAlignmentOptions.TopLeft;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(102, -12), new Vector2(-114, 28));
        EnableAutoSize(name, 14, 21);
        TextMeshProUGUI role = FixedText(card.transform, "Role", Lit(""), 13, AccSub);
        role.alignment = TextAlignmentOptions.TopLeft;
        role.textWrappingMode = TextWrappingModes.Normal;
        SetRect(role.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(102, -42), new Vector2(-114, 34));
        EnableAutoSize(role, 9, 13);

        Image statusBg = AddFixedRounded(card.transform, "Status", AccuseSuspectCard.StatusInvestigating, 8);
        SetRect(statusBg.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(102, 12), new Vector2(96, 24));
        TextMeshProUGUI status = FixedText(statusBg.transform, "Text", Lit(""), 12, Color.white, bold: true);
        status.textWrappingMode = TextWrappingModes.NoWrap;
        Inset(status.rectTransform, 4);
        EnableAutoSize(status, 8, 12);

        c.portrait = portrait;
        c.portraitPlaceholder = placeholder;
        c.nameText = name;
        c.roleText = role;
        c.statusText = status;
        c.statusBg = statusBg;
        c.selectedFrame = selected.gameObject;
        return c;
    }

    private static AccuseEvidenceSlot BuildAccuseSlot(Transform row)
    {
        Image face = AddFixedRounded(row, "Slot Template", AccCardBg, 12);
        face.raycastTarget = true;
        face.rectTransform.sizeDelta = new Vector2(104, 136);
        var slot = face.gameObject.AddComponent<AccuseEvidenceSlot>();
        slot.button = face.gameObject.AddComponent<Button>();
        SetupButtonColors(slot.button, face);

        GameObject empty = CreateRect("Empty", face.transform);
        Stretch((RectTransform)empty.transform);
        Image dashed = AddFixedImage(empty.transform, "Dashed", _roundedDashed, DialogBorder);
        dashed.type = Image.Type.Tiled;
        dashed.pixelsPerUnitMultiplier = 1f;
        Inset(dashed.rectTransform, 6);
        TextMeshProUGUI plus = FixedText(empty.transform, "Plus", Lit("+"), 34, DialogBorder, bold: true);
        SetRect(plus.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(60, 50));

        Image frame = AddFixedRounded(face.transform, "Frame", Hex("#F3E7CF"), 8);
        SetRect(frame.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(72, 72));
        (Image icon, GameObject fallback) = AddClueIcon(frame.transform, 56);

        TextMeshProUGUI name = FixedText(face.transform, "Name", K("acc_slot_empty"), 13, DialogText, bold: true);
        Object.DestroyImmediate(name.GetComponent<LocalizedText>());
        name.textWrappingMode = TextWrappingModes.Normal;
        SetRect(name.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(-12, 40));
        EnableAutoSize(name, 9, 13);

        slot.icon = icon;
        slot.iconFallback = fallback;
        slot.emptyMark = empty;
        slot.nameText = name;
        // Ô trống: ẩn khung icon (khung chỉ hiện khi có món — script bật / tắt icon; khung để luôn hiện cho gọn).
        return slot;
    }

    /// <summary>Hộp thoại kiểu màn 對質 (viền kem, nền tối, nhãn người nói, mũi tên tiếp).</summary>
    private static void BuildDialogBox(Transform parent, UnityAction onTap, float bottom, out TextMeshProUGUI dialog,
        out GameObject mark, out GameObject tagGo, out TextMeshProUGUI speaker, out PillFit speakerFit)
    {
        const float height = 168f;
        Image box = AddFixedRounded(parent, "Dialog Box", DialogBorder, 16);
        SetRect(box.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, bottom), new Vector2(-24, height));
        AddTapButton(box, onTap);
        Image fill = AddFixedRounded(box.transform, "Fill", DialogBg, 14);
        Inset(fill.rectTransform, 2.5f);
        dialog = FixedText(fill.transform, "Text", Lit(""), 17, DialogText);
        dialog.alignment = TextAlignmentOptions.TopLeft;
        dialog.textWrappingMode = TextWrappingModes.Normal;
        dialog.lineSpacing = 8;
        Stretch(dialog.rectTransform);
        dialog.rectTransform.offsetMin = new Vector2(18, 26);
        dialog.rectTransform.offsetMax = new Vector2(-18, -26);
        EnableAutoSize(dialog, 12, 17);
        mark = BuildPixelIconFixed(fill.transform, "Continue", D3ArrowDownPixels, 2.5f, SpeakerBg);
        var markRect = (RectTransform)mark.transform;
        markRect.anchorMin = markRect.anchorMax = new Vector2(1, 0);
        markRect.anchoredPosition = new Vector2(-22, 16);
        mark.SetActive(false);

        Image tag = AddFixedRounded(box.transform, "Speaker Tag", SpeakerBg, 8);
        SetRect(tag.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(120, 30));
        speaker = FixedText(tag.transform, "Name", Lit("陳學長"), 15, SpeakerText, bold: true);
        speaker.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(speaker.rectTransform);
        speakerFit = tag.gameObject.AddComponent<PillFit>();
        speakerFit.text = speaker;
        speakerFit.padding = new Vector2(14, 4);
        speakerFit.fitHeight = false;
        speakerFit.minWidth = 72;
        speakerFit.Fit();
        tagGo = tag.gameObject;
    }

    private static GameObject BuildAccuseResult(Transform safe, CaseAccusationScreen screen, out TextMeshProUGUI body,
        out TextMeshProUGUI next, out GameObject reportButton)
    {
        Image scrim = NbImage(safe, "Result", NotebookTone.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        scrim.rectTransform.offsetMin = new Vector2(-400, -400);
        scrim.rectTransform.offsetMax = new Vector2(400, 400);

        Image paper = NbRounded(scrim.transform, "Card", NotebookTone.Photo, 8, raycast: true);
        Centered(paper.rectTransform, Vector2.zero, new Vector2(318, 0));
        AddColumnLayout(paper.gameObject, new RectOffset(22, 22, 26, 20), 10);
        paper.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        AddTape(paper.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(96, 24), -3f);

        RectTransform stampRow = AddFixedRow(paper.transform, "Stamp Row", 34);
        PillFit stamp = NbStamp(stampRow, "Stamp", K("acc_result_title"), NotebookTone.Stamp, 18, out _, out _);
        SetRect((RectTransform)stamp.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        stamp.transform.localRotation = Quaternion.Euler(0, 0, -4f);
        stamp.Fit();

        body = NbColumnText(paper.transform, "Body", Lit(""), 15, NotebookTone.Ink);
        body.lineSpacing = 6;
        next = NbColumnText(paper.transform, "Next", Lit(""), 15, NotebookTone.Highlight, hand: true);
        next.fontStyle = FontStyles.Bold;
        AddSpacer(paper.transform, 4);
        Button report = CreateRaisedButton(paper.transform, "Report Button", 52, PrimaryStyle, screen.OpenReportFromResult, out RectTransform reportContent);
        TextMeshProUGUI reportLabel = UseBoldFont(AddText(reportContent, "Label", K("rep_open"), 17, FontStyles.Normal));
        Themed(reportLabel, ThemeToken.BtnFg);
        Inset(reportLabel.rectTransform, 10);
        EnableAutoSize(reportLabel, 12, 17);
        report.gameObject.SetActive(false);
        reportButton = report.gameObject;
        // 「前往校史館！」: chỉ đúng lần đầu → bản đồ khuôn viên, chọn sẵn ghim (chữ đặt lúc chạy theo tên địa điểm).
        Button go = CreateRaisedButton(paper.transform, "Go Button", 52, PrimaryStyle, screen.GoToNextLocation, out RectTransform goContent);
        TextMeshProUGUI goLabel = UseBoldFont(AddText(goContent, "Label", Lit(""), 17, FontStyles.Normal));
        Themed(goLabel, ThemeToken.BtnFg);
        Inset(goLabel.rectTransform, 10);
        EnableAutoSize(goLabel, 12, 17);
        go.gameObject.SetActive(false);
        screen.resultGoButton = go.gameObject;
        screen.resultGoLabel = goLabel;
        AddMenuButton(paper.transform, "Close Button", 48, SheetOutlineStyle, screen.Close, K("nb_close"), 16, ThemeToken.Ink);
        screen.resultCloseButton = paper.transform.Find("Close Button").gameObject;
        AddCardDismiss(paper.transform, screen.Close);

        scrim.gameObject.SetActive(false);
        return scrim.gameObject;
    }

    // ---------- 結案報告 ----------

    private static CaseReportOverlay BuildReport(Transform root, CaseUIController controller, CaseScenario scenario)
    {
        GameObject holder = AddOverlayHolder(root, "Case Report", ReportSortingOrder);
        var rep = holder.AddComponent<CaseReportOverlay>();
        rep.controller = controller;

        GameObject overlay = CreateRect("Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);
        Image scrim = NbImage(overlay.transform, "Backdrop", NotebookTone.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        AddTapButton(scrim, rep.OnPaperTapped);

        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();

        // Tờ giấy kẻ dòng (style sổ D2), cuộn được nếu màn thấp.
        Image paper = NbRounded(safe.transform, "Paper", NotebookTone.Paper, 10, raycast: true);
        Stretch(paper.rectTransform);
        paper.rectTransform.offsetMin = new Vector2(14, 16);
        paper.rectTransform.offsetMax = new Vector2(-14, -16);
        AddTapButton(paper, rep.OnPaperTapped);
        Image lines = NbImage(paper.transform, "Lines", NotebookTone.PaperLine, CaseIconGenerator.LinedPaper);
        lines.type = Image.Type.Tiled;
        lines.pixelsPerUnitMultiplier = 1f;
        Stretch(lines.rectTransform);
        lines.rectTransform.offsetMin = new Vector2(0, 8);
        lines.rectTransform.offsetMax = new Vector2(0, -64);
        Image margin = NbImage(paper.transform, "Margin", NotebookTone.Margin);
        SetRect(margin.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(2, 0));
        AddTape(paper.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(110, 26), 2f);

        TextMeshProUGUI title = NbText(paper.transform, "Title", K("rep_title"), 26, NotebookTone.Ink, hand: true);
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(42, -18), new Vector2(-100, 38));
        EnableAutoSize(title, 16, 26);
        Image close = NbRounded(paper.transform, "Close Button", NotebookTone.Tab, 10, raycast: true);
        SetRect(close.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -10), new Vector2(40, 40));
        var closeButton = close.gameObject.AddComponent<Button>();
        SetupButtonColors(closeButton, close);
        UnityEventTools.AddPersistentListener(closeButton.onClick, rep.Close);
        NbPixelIcon(close.transform, "X", ClosePixels, 2.5f, NotebookTone.Ink);

        ScrollRect scroll = AddScroll(paper.transform, "Scroll", horizontal: false, out RectTransform column);
        Stretch((RectTransform)scroll.transform);
        ((RectTransform)scroll.transform).offsetMin = new Vector2(40, 84);
        ((RectTransform)scroll.transform).offsetMax = new Vector2(-14, -60);
        AddColumnLayout(column.gameObject, new RectOffset(2, 4, 2, 12), 12);
        // Chạm vùng chữ cũng = hiện hết (viewport nhận chạm, kéo vẫn cuộn).
        AddTapButton(scroll.viewport.GetComponent<Image>(), rep.OnPaperTapped);

        TextMeshProUGUI caseLine = NbColumnText(column, "Case Line", Lit(""), 13, NotebookTone.Sub, hand: true);

        // 犯人
        GameObject culpritRow = CreateRect("Culprit Row", column);
        AddColumnLayout(culpritRow, new RectOffset(0, 0, 0, 0), 4);
        TextMeshProUGUI culpritLabel = NbColumnText(culpritRow.transform, "Label", K("rep_culprit"), 13, NotebookTone.Stamp, hand: true);
        RectTransform culpritBody = AddFixedRow(culpritRow.transform, "Body", 72);
        (Image culpritPortrait, _) = AddPortraitFrame(culpritBody, new Vector2(0, 0), new Vector2(60, 70));
        TextMeshProUGUI culpritName = NbText(culpritBody, "Name", Lit(""), 24, NotebookTone.Ink, hand: true);
        culpritName.alignment = TextAlignmentOptions.MidlineLeft;
        culpritName.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(culpritName.rectTransform);
        culpritName.rectTransform.offsetMin = new Vector2(74, 0);
        EnableAutoSize(culpritName, 14, 24);

        // 犯案動機
        GameObject motiveRow = CreateRect("Motive Row", column);
        AddColumnLayout(motiveRow, new RectOffset(0, 0, 0, 0), 4);
        TextMeshProUGUI motiveLabel = NbColumnText(motiveRow.transform, "Label", K("rep_motive"), 13, NotebookTone.Stamp, hand: true);
        TextMeshProUGUI motiveText = NbColumnText(motiveRow.transform, "Text", Lit(""), 16, NotebookTone.Ink, hand: true);
        motiveText.lineSpacing = 4;

        // 主要證據
        GameObject evidenceRow = CreateRect("Evidence Row", column);
        AddColumnLayout(evidenceRow, new RectOffset(0, 0, 0, 0), 6);
        TextMeshProUGUI evidenceLabel = NbColumnText(evidenceRow.transform, "Label", K("rep_evidence"), 13, NotebookTone.Stamp, hand: true);
        GameObject evidenceList = CreateRect("List", evidenceRow.transform);
        AddColumnLayout(evidenceList, new RectOffset(0, 0, 0, 0), 6);
        RectTransform evTemplate = AddFixedRow(evidenceList.transform, "Evidence Template", 40);
        Image evFrame = NbRounded(evTemplate, "Frame", NotebookTone.Photo, 4);
        SetRect(evFrame.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(40, 40));
        // "Icon" / "Icon Fallback" là con trực tiếp của hàng (script tìm theo tên), nằm giữa khung.
        (Image evIcon, GameObject evFallback) = AddClueIcon(evTemplate, 30);
        SetRect(evIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20, 0), new Vector2(30, 30));
        var fbRect = (RectTransform)evFallback.transform;
        fbRect.anchorMin = fbRect.anchorMax = new Vector2(0, 0.5f);
        fbRect.anchoredPosition = new Vector2(20, 0);
        TextMeshProUGUI evName = NbText(evTemplate, "Name", Lit(""), 17, NotebookTone.Ink, hand: true);
        evName.alignment = TextAlignmentOptions.MidlineLeft;
        evName.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(evName.rectTransform);
        evName.rectTransform.offsetMin = new Vector2(50, 0);
        EnableAutoSize(evName, 11, 17);

        // 日期
        GameObject dateRow = CreateRect("Date Row", column);
        AddColumnLayout(dateRow, new RectOffset(0, 0, 0, 0), 4);
        TextMeshProUGUI dateLabel = NbColumnText(dateRow.transform, "Label", K("rep_date"), 13, NotebookTone.Stamp, hand: true);
        TextMeshProUGUI dateText = NbColumnText(dateRow.transform, "Text", Lit(""), 17, NotebookTone.Ink, hand: true);

        // 偵探簽名
        GameObject signRow = CreateRect("Sign Row", column);
        AddColumnLayout(signRow, new RectOffset(0, 0, 0, 0), 4);
        TextMeshProUGUI signLabel = NbColumnText(signRow.transform, "Label", K("rep_sign"), 13, NotebookTone.Stamp, hand: true);
        TMP_InputField input = BuildSignatureInput(signRow.transform);
        var guard = input.gameObject.AddComponent<SignatureFontGuard>();
        guard.targets = new TMP_Text[] { input.textComponent };
        guard.primaryFont = HandFont;
        guard.fallbackFont = _boldFont;

        // Nút 「結案」 (dưới cùng tờ giấy).
        Button closeCase = CreateRaisedButton(paper.transform, "Close Case Button", 56, PrimaryStyle, rep.CloseCase, out RectTransform ccContent);
        SetRect((RectTransform)closeCase.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(14, 18), new Vector2(-68, 56));
        TextMeshProUGUI ccLabel = UseBoldFont(AddText(ccContent, "Label", K("rep_close"), 19, FontStyles.Normal));
        Themed(ccLabel, ThemeToken.BtnFg);
        Inset(ccLabel.rectTransform, 10);
        EnableAutoSize(ccLabel, 12, 19);

        // Con dấu đỏ 「結案」 (đè lên giấy, góc phải dưới).
        var stamp = (RectTransform)CreateRect("Stamp", paper.transform).transform;
        SetRect(stamp, new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-86, 150), new Vector2(128, 128));
        stamp.localRotation = Quaternion.Euler(0, 0, -14f);
        var stampGroup = stamp.gameObject.AddComponent<CanvasGroup>();
        stampGroup.blocksRaycasts = false;
        Image ring = AddFixedImage(stamp, "Ring", CaseD4SpriteGenerator.Load(CaseD4SpriteGenerator.StampRingPath), Color.white);
        Stretch(ring.rectTransform);
        TextMeshProUGUI stampText = FixedText(stamp, "Text", K("rep_stamp"), 34, StampRed, bold: true);
        Object.DestroyImmediate(stampText.GetComponent<LocalizedText>());
        stampText.textWrappingMode = TextWrappingModes.NoWrap;
        Inset(stampText.rectTransform, 22);
        EnableAutoSize(stampText, 12, 34);
        stamp.gameObject.SetActive(false);

        rep.overlay = overlay;
        rep.paper = paper.rectTransform;
        rep.closeButton = close.gameObject;
        rep.caseLine = caseLine;
        rep.culpritRow = culpritRow;
        rep.culpritLabel = culpritLabel;
        rep.culpritPortrait = culpritPortrait;
        rep.culpritName = culpritName;
        rep.motiveRow = motiveRow;
        rep.motiveLabel = motiveLabel;
        rep.motiveText = motiveText;
        rep.evidenceRow = evidenceRow;
        rep.evidenceLabel = evidenceLabel;
        rep.evidenceParent = (RectTransform)evidenceList.transform;
        rep.evidenceTemplate = evTemplate.gameObject;
        rep.dateRow = dateRow;
        rep.dateLabel = dateLabel;
        rep.dateText = dateText;
        rep.signRow = signRow;
        rep.signLabel = signLabel;
        rep.signInput = input;
        rep.signatureGuard = guard;
        rep.closeCaseButton = closeCase;
        rep.stamp = stamp;
        rep.stampGroup = stampGroup;
        rep.stampText = stampText;
        overlay.SetActive(false);
        return rep;
    }

    /// <summary>Ô chữ ký: gạch chân, chữ WenKai nghiêng, tối đa 12 ký tự, một dòng.</summary>
    private static TMP_InputField BuildSignatureInput(Transform parent)
    {
        var go = new GameObject("Signature Input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(TMP_InputField), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var layout = go.GetComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = 54;
        var hit = go.GetComponent<Image>();
        hit.color = new Color(1, 1, 1, 0.001f); // vùng chạm (gần như trong suốt)
        hit.raycastTarget = true;
        Image underline = NbImage(go.transform, "Underline", NotebookTone.Ink);
        SetRect(underline.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(-8, 2));

        var area = (RectTransform)CreateRect("Text Area", go.transform).transform;
        Stretch(area);
        area.offsetMin = new Vector2(6, 6);
        area.offsetMax = new Vector2(-6, -2);
        area.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI placeholder = NbText(area, "Placeholder", Lit(""), 18, NotebookTone.Sub, hand: true);
        placeholder.alignment = TextAlignmentOptions.MidlineLeft;
        placeholder.fontStyle = FontStyles.Italic;
        Stretch(placeholder.rectTransform);
        TextMeshProUGUI text = NbText(area, "Text", Lit(""), 28, NotebookTone.Ink, hand: true);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.fontStyle = FontStyles.Italic;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(text.rectTransform);

        var input = go.GetComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.fontAsset = text.font;
        input.pointSize = 28;
        input.characterLimit = 12;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.targetGraphic = hit;
        input.caretWidth = 2;
        input.customCaretColor = true;
        input.caretColor = NotebookColor.Get(NotebookTone.Ink, false);
        return input;
    }

    // ---------- Màn kết ----------

    private static CaseEndingOverlay BuildEnding(Transform root, CaseUIController controller, AnamorphARUIFlow flow)
    {
        GameObject holder = AddOverlayHolder(root, "Case Ending", EndingSortingOrder);
        var end = holder.AddComponent<CaseEndingOverlay>();
        end.controller = controller;
        end.flow = flow;

        GameObject overlay = CreateRect("Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);
        Image backdrop = AddFixedImage(overlay.transform, "Backdrop", null, EndingBg, raycast: true);
        Stretch(backdrop.rectTransform);
        AddTapButton(backdrop, end.OnTapped);

        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();
        var pages = (RectTransform)CreateRect("Pages", safe.transform).transform;
        Stretch(pages);
        var pageGroup = pages.gameObject.AddComponent<CanvasGroup>();

        // a) Bản đồ kho báu.
        var mapPage = (RectTransform)CreateRect("Map Page", pages).transform;
        Stretch(mapPage);
        TextMeshProUGUI mapTitle = FixedText(mapPage, "Title", K("mystery_title"), 26, EndingWarm, bold: true);
        mapTitle.textWrappingMode = TextWrappingModes.Normal;
        SetRect(mapTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(-48, 70));
        EnableAutoSize(mapTitle, 16, 26);
        Object.DestroyImmediate(mapTitle.GetComponent<LocalizedText>());
        const float mapScale = 3.4f;
        var mapRect = (RectTransform)CreateRect("Map", mapPage).transform;
        SetRect(mapRect, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -122),
            new Vector2(CaseD4SpriteGenerator.MapWidth * mapScale, CaseD4SpriteGenerator.MapHeight * mapScale));
        mapRect.localRotation = Quaternion.Euler(0, 0, -2f);
        Image mapShadow = AddFixedImage(mapRect, "Shadow", CaseD4SpriteGenerator.Load(CaseD4SpriteGenerator.TreasureMapPath), new Color(0, 0, 0, 0.5f));
        Stretch(mapShadow.rectTransform);
        mapShadow.rectTransform.anchoredPosition = new Vector2(6, -8);
        Image map = AddFixedImage(mapRect, "Image", CaseD4SpriteGenerator.Load(CaseD4SpriteGenerator.TreasureMapPath), Color.white);
        Stretch(map.rectTransform);
        Image fog = AddFixedImage(mapRect, "Fog", CaseD4SpriteGenerator.Load(CaseD4SpriteGenerator.TreasureFogPath), new Color(1, 1, 1, 0.7f));
        Stretch(fog.rectTransform);

        var mapText = (RectTransform)CreateRect("Text", mapPage).transform;
        Stretch(mapText);
        mapText.offsetMin = new Vector2(28, 92);
        mapText.offsetMax = new Vector2(-28, -(122 + CaseD4SpriteGenerator.MapHeight * mapScale + 22));
        AddColumnLayout(mapText.gameObject, new RectOffset(0, 0, 0, 0), 12);
        TextMeshProUGUI mapBody = FixedText(mapText, "Body", K("mystery_body"), 15, EndingText);
        Object.DestroyImmediate(mapBody.GetComponent<LocalizedText>());
        mapBody.alignment = TextAlignmentOptions.TopLeft;
        mapBody.textWrappingMode = TextWrappingModes.Normal;
        mapBody.lineSpacing = 6;
        TextMeshProUGUI teaser = FixedText(mapText, "Teaser", K("mystery_teaser"), 17, EndingWarm, bold: true);
        Object.DestroyImmediate(teaser.GetComponent<LocalizedText>());
        teaser.alignment = TextAlignmentOptions.TopLeft;
        teaser.fontStyle = FontStyles.Italic;
        teaser.textWrappingMode = TextWrappingModes.Normal;
        Image tbcBg = AddFixedRounded(mapPage, "TBC", StampRed, 6);
        SetRect(tbcBg.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 54), new Vector2(120, 34));
        tbcBg.rectTransform.localRotation = Quaternion.Euler(0, 0, 4f);
        TextMeshProUGUI tbc = FixedText(tbcBg.transform, "Text", K("end_tbc"), 17, Color.white, bold: true);
        Object.DestroyImmediate(tbc.GetComponent<LocalizedText>());
        tbc.textWrappingMode = TextWrappingModes.NoWrap;
        Inset(tbc.rectTransform, 4);
        EnableAutoSize(tbc, 10, 17);

        // b) Tin nhắn (khung chat như màn mở đầu, màu theo theme).
        var chatPage = (RectTransform)CreateRect("Chat Page", pages).transform;
        Stretch(chatPage);
        Image chatBg = AddImage(chatPage, "Bg", null, ThemeToken.Bg, raycast: true);
        Stretch(chatBg.rectTransform);
        chatBg.rectTransform.offsetMin = new Vector2(-400, -400);
        chatBg.rectTransform.offsetMax = new Vector2(400, 400);
        AddTapButton(chatBg, end.OnTapped);
        var header = (RectTransform)CreateRect("Header", chatPage).transform;
        SetRect(header, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(-2 * Margin, 52));
        Sprite avatarSprite = CaseRealPortraits.HelperEndingAvatarPreview; // 林學姊 vui (CaseEmail.endingAvatar)
        Image avatar = BuildChatAvatar(header, "Avatar", 44, avatarSprite);
        SetRect(avatar.transform.parent as RectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(44, 44));
        TextMeshProUGUI chatName = UseBoldFont(AddText(header, "Sender", Lit(""), 18, FontStyles.Normal));
        Themed(chatName, ThemeToken.Ink);
        chatName.alignment = TextAlignmentOptions.BottomLeft;
        chatName.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(chatName.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(0, 0), new Vector2(56, 1), new Vector2(-56, 0));
        EnableAutoSize(chatName, 13, 18);
        TextMeshProUGUI chatRole = AddText(header, "Role", Lit(""), 12, FontStyles.Normal);
        Themed(chatRole, ThemeToken.Sub);
        chatRole.alignment = TextAlignmentOptions.TopLeft;
        chatRole.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(chatRole.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(56, -2), new Vector2(-56, 0));
        EnableAutoSize(chatRole, 9, 12);
        Image divider = AddImage(header, "Divider", null, ThemeToken.Line);
        SetRect(divider.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(0, 1));

        ScrollRect chatScroll = AddScroll(chatPage, "Scroll", horizontal: false, out RectTransform chat);
        Stretch((RectTransform)chatScroll.transform);
        ((RectTransform)chatScroll.transform).offsetMin = new Vector2(0, 60);
        ((RectTransform)chatScroll.transform).offsetMax = new Vector2(0, -80);
        AddColumnLayout(chat.gameObject, new RectOffset((int)Margin, (int)Margin, 8, 20), 10);
        AddTapButton(chatScroll.viewport.GetComponent<Image>(), end.OnTapped);
        RectTransform timeRow = AddFixedRow(chat, "Time Row", 24);
        PillFit timePill = AddLabelPill(timeRow, "Time", Lit(""), ThemeToken.Pale, ThemeToken.Sub, 11, bold: false,
            padding: new Vector2(10, 3), radius: 10, anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 0.5f), position: Vector2.zero);
        GameObject bubble = BuildChatBubbleRow(chat, "Bubble Template", avatarSprite, out _);
        bubble.SetActive(false);
        GameObject typing = BuildChatBubbleRow(chat, "Typing", avatarSprite, out TextMeshProUGUI typingText);
        typingText.text = ". . .";
        Themed(typingText, ThemeToken.Sub);
        typing.SetActive(false);

        // c) Thành tích (thẻ giấy sổ tay).
        var statsPage = (RectTransform)CreateRect("Stats Page", pages).transform;
        Stretch(statsPage);
        Image card = NbRounded(statsPage, "Card", NotebookTone.Photo, 8, raycast: true);
        SetRect(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(330, 0));
        AddColumnLayout(card.gameObject, new RectOffset(24, 24, 30, 22), 10);
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        AddTape(card.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(100, 24), 3f);
        TextMeshProUGUI solved = NbColumnText(card.transform, "Solved", K("obj_done"), 26, NotebookTone.Stamp, hand: true);
        solved.alignment = TextAlignmentOptions.Top;
        Object.DestroyImmediate(solved.GetComponent<LocalizedText>());
        NbColumnText(card.transform, "Stats Title", K("end_stats_title"), 13, NotebookTone.Sub, hand: true).alignment = TextAlignmentOptions.Top;
        AddSpacer(card.transform, 2);
        TextMeshProUGUI statClues = AddStatRow(card.transform, "Clues", "end_stat_clues");
        TextMeshProUGUI statPresent = AddStatRow(card.transform, "Wrong Present", "end_stat_wrong_present");
        TextMeshProUGUI statAccuse = AddStatRow(card.transform, "Wrong Accuse", "end_stat_wrong_accuse");
        TextMeshProUGUI statTime = AddStatRow(card.transform, "Time", "end_stat_time");
        TextMeshProUGUI statName = AddStatRow(card.transform, "Name", "end_stat_name", valueWidth: 180);
        statName.fontSize = 22;
        statName.fontStyle = FontStyles.Italic;
        var nameGuard = statName.gameObject.AddComponent<SignatureFontGuard>();
        nameGuard.targets = new TMP_Text[] { statName };
        nameGuard.primaryFont = HandFont;
        nameGuard.fallbackFont = _boldFont;

        Button back = CreateRaisedButton(safe.transform, "Back Button", 56, PrimaryStyle, end.BackToMap, out RectTransform backContent);
        SetRect((RectTransform)back.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(-48, 56));
        TextMeshProUGUI backLabel = UseBoldFont(AddText(backContent, "Label", K("end_back_map"), 18, FontStyles.Normal));
        Themed(backLabel, ThemeToken.BtnFg);
        Inset(backLabel.rectTransform, 10);
        EnableAutoSize(backLabel, 12, 18);
        back.gameObject.SetActive(false);

        TextMeshProUGUI tapHint = FixedText(safe.transform, "Tap Hint", Lit(""), 13, new Color(EndingText.r, EndingText.g, EndingText.b, 0.7f));
        SetRect(tapHint.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(-40, 28));
        tapHint.raycastTarget = false;

        end.overlay = overlay;
        end.tapHint = tapHint;
        end.pageGroup = pageGroup;
        end.mapPage = mapPage.gameObject;
        end.mapImage = mapRect;
        end.fog = fog;
        end.mapTitle = mapTitle;
        end.mapBody = mapBody;
        end.mapTeaser = teaser;
        end.tbcLabel = tbc;
        end.chatPage = chatPage.gameObject;
        end.chatAvatar = avatar;
        end.chatName = chatName;
        end.chatRole = chatRole;
        end.chatTime = timePill.text;
        end.bubbleTemplate = bubble;
        end.bubbleParent = chat;
        end.typingIndicator = typing;
        end.chatScroll = chatScroll;
        end.statsPage = statsPage.gameObject;
        end.solvedTitle = solved;
        end.statClues = statClues;
        end.statWrongPresent = statPresent;
        end.statWrongAccuse = statAccuse;
        end.statTime = statTime;
        end.statName = statName;
        end.nameGuard = nameGuard;
        end.backButton = back.gameObject;
        chatPage.gameObject.SetActive(false);
        statsPage.gameObject.SetActive(false);
        overlay.SetActive(false);
        return end;
    }

    /// <summary>Hàng bong bóng chat (avatar nhỏ + bong bóng Card viền Line), giống "Bubble Template" của màn mở đầu.</summary>
    private static GameObject BuildChatBubbleRow(Transform parent, string name, Sprite avatarSprite, out TextMeshProUGUI message)
    {
        GameObject row = CreateRect(name, parent);
        var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 8;
        rowLayout.padding = new RectOffset(0, 40, 0, 0);
        rowLayout.childAlignment = TextAnchor.UpperLeft;
        rowLayout.childControlWidth = rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;

        Image smallAvatar = BuildChatAvatar(row.transform, "Avatar", 30, avatarSprite);
        smallAvatar.name = "Avatar Face";
        var smallSize = smallAvatar.transform.parent.gameObject.AddComponent<LayoutElement>();
        smallSize.minWidth = smallSize.preferredWidth = 30;
        smallSize.minHeight = smallSize.preferredHeight = 30;
        smallSize.flexibleWidth = smallSize.flexibleHeight = 0;

        (Image border, Image fill) = Outlined(row.transform, "Bubble", ThemeToken.Line, ThemeToken.Card, 16, 1.5f);
        var bubbleSize = border.gameObject.AddComponent<LayoutElement>();
        bubbleSize.preferredWidth = 1;
        bubbleSize.flexibleWidth = 1;
        var outer = border.gameObject.AddComponent<HorizontalLayoutGroup>();
        outer.padding = new RectOffset(2, 2, 2, 2);
        outer.childControlWidth = outer.childControlHeight = true;
        outer.childForceExpandWidth = outer.childForceExpandHeight = true;
        var inner = fill.gameObject.AddComponent<VerticalLayoutGroup>();
        inner.padding = new RectOffset(12, 12, 9, 10);
        inner.childControlWidth = inner.childControlHeight = true;
        inner.childForceExpandWidth = true;
        inner.childForceExpandHeight = false;
        message = AddText(fill.transform, "Text", Lit(""), 15, FontStyles.Normal);
        Themed(message, ThemeToken.Ink);
        message.alignment = TextAlignmentOptions.TopLeft;
        message.lineSpacing = 6;
        message.textWrappingMode = TextWrappingModes.Normal;
        return row;
    }

    private static TextMeshProUGUI AddStatRow(Transform column, string name, string labelKey, float valueWidth = 84)
    {
        RectTransform row = AddFixedRow(column, name + " Row", 38);
        // Nhãn dài (vd "Wrong evidence in the confrontation") được xuống 2 dòng thay vì thu nhỏ quá mức.
        TextMeshProUGUI label = NbText(row, "Label", K(labelKey), 15, NotebookTone.Sub, hand: true);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.lineSpacing = -12;
        Stretch(label.rectTransform);
        label.rectTransform.offsetMax = new Vector2(-(valueWidth + 8), 0);
        EnableAutoSize(label, 12, 15);
        Image dots = NbImage(row, "Line", NotebookTone.PaperLine);
        SetRect(dots.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(0, 1));
        TextMeshProUGUI value = NbText(row, "Value", Lit(""), 19, NotebookTone.Ink, hand: true);
        value.alignment = TextAlignmentOptions.MidlineRight;
        value.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(value.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(valueWidth, 0));
        EnableAutoSize(value, 11, 22);
        return value;
    }

    // ---------- Hộp xác nhận ----------

    private static CaseConfirmDialog BuildConfirmDialog(Transform root, CaseUIController controller, AnamorphARUIFlow flow)
    {
        GameObject holder = AddOverlayHolder(root, "Case Confirm Dialog", ConfirmSortingOrder);
        var dlg = holder.AddComponent<CaseConfirmDialog>();
        dlg.controller = controller;
        dlg.flow = flow;

        GameObject overlay = CreateRect("Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);
        Image scrim = AddFixedImage(overlay.transform, "Backdrop", null, new Color(0, 0, 0, 0.55f), raycast: true);
        Stretch(scrim.rectTransform);
        AddTapButton(scrim, dlg.Cancel);

        (Image border, Image fill) = Outlined(overlay.transform, "Card", ThemeToken.Line, ThemeToken.Card, 20, 1.5f);
        border.raycastTarget = true;
        Centered(border.rectTransform, Vector2.zero, new Vector2(320, 0));
        var outer = border.gameObject.AddComponent<HorizontalLayoutGroup>();
        outer.padding = new RectOffset(2, 2, 2, 2);
        outer.childControlWidth = outer.childControlHeight = true;
        outer.childForceExpandWidth = outer.childForceExpandHeight = true;
        border.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        AddColumnLayout(fill.gameObject, new RectOffset(20, 20, 20, 18), 12);

        TextMeshProUGUI title = UseBoldFont(AddColumnText(fill.transform, Lit(""), 18, ThemeToken.Ink));
        title.name = "Title";
        title.textWrappingMode = TextWrappingModes.Normal;
        TextMeshProUGUI body = AddColumnText(fill.transform, Lit(""), 14, ThemeToken.Sub);
        body.name = "Body";
        body.textWrappingMode = TextWrappingModes.Normal;
        body.lineSpacing = 4;

        GameObject buttons = CreateRect("Buttons", fill.transform);
        buttons.AddComponent<LayoutElement>().minHeight = 48;
        var row = buttons.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 10;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = true;
        CreateRaisedButton(buttons.transform, "Cancel Button", 46, SheetOutlineStyle, dlg.Cancel, out RectTransform cancelContent);
        TextMeshProUGUI cancel = UseBoldFont(AddText(cancelContent, "Label", Lit(""), 16, FontStyles.Normal));
        Themed(cancel, ThemeToken.Ink);
        Inset(cancel.rectTransform, 8);
        EnableAutoSize(cancel, 11, 16);
        CreateRaisedButton(buttons.transform, "OK Button", 46, SmallPrimaryStyle, dlg.Confirm, out RectTransform okContent);
        TextMeshProUGUI ok = UseBoldFont(AddText(okContent, "Label", Lit(""), 16, FontStyles.Normal));
        Themed(ok, ThemeToken.BtnFg);
        Inset(ok.rectTransform, 8);
        EnableAutoSize(ok, 11, 16);

        dlg.overlay = overlay;
        dlg.title = title;
        dlg.body = body;
        dlg.okLabel = ok;
        dlg.cancelLabel = cancel;
        overlay.SetActive(false);
        return dlg;
    }

    // ---------- Nút 「指認犯人」 ----------

    private static void AddSheetAccuseButton(GameObject campusPanel)
    {
        SpotSheet sheet = campusPanel.GetComponentInChildren<SpotSheet>(true);
        CampusMapScreen screen = campusPanel.GetComponent<CampusMapScreen>();
        if (sheet == null || sheet.panel == null || screen == null)
        {
            Debug.LogWarning("[Builder] Không thấy SpotSheet / CampusMapScreen — bỏ qua nút 指認犯人 trong sheet.");
            return;
        }
        Button button = CreateRaisedButton(sheet.panel, "Accuse Action", 56, PrimaryStyle, screen.OnSheetAccuse, out RectTransform content);
        TextMeshProUGUI label = UseBoldFont(AddText(content, "Label", K("acc_start"), 18, FontStyles.Normal));
        Themed(label, ThemeToken.BtnFg);
        Inset(label.rectTransform, 10);
        EnableAutoSize(label, 13, 18);
        if (sheet.confrontAction?.root != null)
            button.transform.SetSiblingIndex(sheet.confrontAction.root.transform.GetSiblingIndex());
        button.gameObject.SetActive(false);
        sheet.accuseAction = new SpotSheet.ActionButton { root = button.gameObject, label = label.GetComponent<LocalizedText>() };
    }

    private static void AddHudAccuseButton(GameObject playPanel)
    {
        CaseHud hud = playPanel.GetComponentInChildren<CaseHud>(true);
        if (hud == null || hud.content == null)
        {
            Debug.LogWarning("[Builder] Không thấy Case Scan HUD — bỏ qua nút 指認犯人 trên màn Play.");
            return;
        }
        Button button = AddFlatButton(hud.content.transform, "Accuse Button", ThemeToken.Warm, 16, hud.StartAccusation);
        var rect = (RectTransform)button.transform;
        SetRect(rect, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, HudBottom + HudButtonSize + 8), new Vector2(150, HudButtonSize));
        TextMeshProUGUI label = UseBoldFont(AddText(rect, "Label", K("acc_start"), 16, FontStyles.Normal));
        Themed(label, ThemeToken.OnWarm);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(label.rectTransform);
        var fit = button.gameObject.AddComponent<PillFit>();
        fit.text = label;
        fit.padding = new Vector2(18, 0);
        fit.fitHeight = false;
        fit.minWidth = 110;
        fit.Fit();
        button.gameObject.SetActive(false);
        hud.accuseButton = button.gameObject;
        hud.accuseLabel = label.GetComponent<LocalizedText>();
        hud.accuseFit = fit;
    }

    // ---------- Sổ tay ----------

    private static void AddNotebookD4(CaseNotebook nb)
    {
        // Dải chọn: 「移除」 bên trái 「取消」.
        if (nb.pickBanner != null)
        {
            Button remove = NbButton(nb.pickBanner.transform, "Remove Button", K("nb_pick_remove"), 38, nb.RemoveSelected,
                NotebookTone.Photo, NotebookTone.Stamp, 14);
            SetRect((RectTransform)remove.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-80, 0), new Vector2(66, 38));
            remove.gameObject.SetActive(false);
            nb.pickRemoveButton = remove.gameObject;
        }

        // Tab 嫌疑人: 「指認犯人」 cuối trang.
        if (nb.suspectParent != null)
        {
            Button accuse = NbButton(nb.suspectParent, "Accuse Button", K("acc_start"), 48, nb.StartAccusation, NotebookTone.Stamp, NotebookTone.Photo, 17);
            accuse.gameObject.SetActive(false);
            nb.accuseButton = accuse.gameObject;
            nb.accuseLabel = accuse.GetComponentInChildren<LocalizedText>(true);
        }

        // Tab 地點: 「撰寫結案報告」 / 「查看結案報告」 + 「重看結局」 (ngay dưới danh sách địa điểm).
        Transform column = nb.locationParent != null ? nb.locationParent.parent : null;
        if (column != null)
        {
            int index = nb.locationParent.GetSiblingIndex() + 1;
            Button report = NbButton(column, "Report Button", K("rep_open"), 48, nb.OpenReport, NotebookTone.Stamp, NotebookTone.Photo, 17);
            report.transform.SetSiblingIndex(index);
            report.gameObject.SetActive(false);
            nb.reportButton = report.gameObject;
            nb.reportLabel = report.GetComponentInChildren<LocalizedText>(true);
            Button ending = NbButton(column, "Ending Button", K("end_replay"), 46, nb.PlayEnding, NotebookTone.Tab, NotebookTone.Ink, 16);
            ending.transform.SetSiblingIndex(index + 1);
            ending.gameObject.SetActive(false);
            nb.endingButton = ending.gameObject;
        }
    }

    // ---------- Cài đặt: 「從頭開始調查」 + debug D4 ----------

    private static void AddCaseSettingsD4(GameObject root, CaseConfirmDialog confirm)
    {
        CaseDebugPanel debug = root.GetComponentInChildren<CaseDebugPanel>(true);
        if (debug == null)
        {
            Debug.LogWarning("[Builder] Không thấy thẻ Case Debug ở Cài đặt — bỏ qua nút 從頭開始調查 / debug D4.");
            return;
        }
        Transform debugCard = debug.transform.Find("Fill");
        Transform caseCard = debug.transform.parent != null ? debug.transform.parent.Find("Case Card/Fill") : null;

        if (caseCard != null && confirm != null)
        {
            CreateRaisedButton(caseCard, "Restart Case Button", 44, SheetOutlineStyle, confirm.AskRestartCase, out RectTransform content);
            TextMeshProUGUI label = UseBoldFont(AddText(content, "Label", K("case_restart"), 15, FontStyles.Normal));
            Themed(label, ThemeToken.Danger);
            Inset(label.rectTransform, 8);
            EnableAutoSize(label, 11, 15);
        }
        else
            Debug.LogWarning("[Builder] Không thấy Case Card — bỏ qua nút 從頭開始調查.");

        if (debugCard == null)
            return;
        // Preset 「已找回檔案」 ngay sau 「已正確指認」.
        GameObject preset = BuildDashedButton(debugCard, "Preset 已找回檔案 File recovered", 40, debug.ApplyFileRecovered,
            Lit("已找回檔案 / File recovered"), out _);
        Transform accused = debugCard.Find("Preset 已正確指認 Accused correctly");
        if (accused != null)
            preset.transform.SetSiblingIndex(accused.GetSiblingIndex() + 1);

        AddColumnText(debugCard, Lit("D4：指認・結案 Accusation & ending"), 12, ThemeToken.Sub);
        var actions = new List<(string label, UnityAction action)>
        {
            ("開始指認 / Start accusation", debug.StartAccusation),
            ("撰寫結案報告 / Open case report", debug.OpenReport),
            ("播放結局 / Play ending", debug.PlayEnding),
        };
        foreach ((string label, UnityAction action) in actions)
            BuildDashedButton(debugCard, "D4 " + label.Replace(" / ", " "), 40, action, Lit(label), out _);
    }
}
#endif
