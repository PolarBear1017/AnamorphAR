#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Phần D — 紅樓失竊案, đợt D3: bảng mật mã (khoá xoay / bàn phím két), màn 對質 (陳宇翔), nút 「開始對質」 trong
/// bottom sheet + HUD màn Play, sổ tay ở chế độ chọn chứng cứ, nút debug.
/// Được Build() gọi qua BuildCaseD3() ngay sau BuildCaseD2(). Chỉ THÊM con mới, không đổi tên / xoá con có sẵn
/// (override của TestScene_UI_Integration trỏ theo đường dẫn tên).
/// Thứ tự Canvas: thanh dưới (gốc 10) · sheet / danh sách địa điểm 30 · bảng mật mã 35 · 對質 36 ·
/// sổ tay khi chọn chứng cứ 37 · thẻ manh mối + thông báo 40.
/// </summary>
public static partial class AnamorphARUIFlowBuilder
{
    private const int LockSortingOrder = 35;
    private const int ConfrontSortingOrder = 36;
    private const int NotebookPickerSortingOrder = 37;

    private static readonly string[] D3ArrowUpPixels = { "...K...", "..KKK..", ".KKKKK.", "KKKKKKK" };
    private static readonly string[] D3ArrowDownPixels = { "KKKKKKK", ".KKKKK.", "..KKK..", "...K..." };
    private static readonly string[] D3ArrowLeftPixels = { "...K", "..KK", ".KKK", "KKKK", ".KKK", "..KK", "...K" };
    private static readonly string[] D3ArrowRightPixels = { "K...", "KK..", "KKK.", "KKKK", "KKK.", "KK..", "K..." };

    // Màu cố định của bảng mật mã / màn 對質 (không theo theme; riêng nền quảng trường thư viện có bản sáng / tối).
    private static readonly Color LockPanelDark = Hex("#2E3346");
    private static readonly Color LockWheelBg = Hex("#1C1F2B");
    private static readonly Color LockDigit = Hex("#F3EEDF");
    private static readonly Color LockBand = new Color(0.94f, 0.70f, 0.29f, 0.22f);
    private static readonly Color LcdBg = Hex("#16241D");
    private static readonly Color LcdText = Hex("#7CF0A0");
    private static readonly Color DialogBg = new Color(0.07f, 0.09f, 0.16f, 0.92f);
    private static readonly Color DialogBorder = Hex("#F3EEDF");
    private static readonly Color DialogText = Hex("#F7F3E8");
    private static readonly Color SpeakerBg = Hex("#F0B34A");
    private static readonly Color SpeakerText = Hex("#1C1C24");
    private static readonly Color ObjectionRed = Hex("#C8463B");
    private static readonly Color ObjectionDark = Hex("#5A1712");
    private static readonly Color TopBarBg = new Color(0.07f, 0.09f, 0.16f, 0.78f);

    // ======================================================================

    /// <summary>Dựng D3 và nối vào các phần đã có. Gọi sau BuildCaseD2.</summary>
    private static void BuildCaseD3(GameObject root, CaseScenario scenario, GameObject playPanel, GameObject campusPanel)
    {
        CaseD3SpriteGenerator.Generate(scenario);
        CaseRealPortraits.Apply(scenario);

        var controller = root.GetComponent<CaseUIController>();
        if (controller == null)
        {
            Debug.LogWarning("[Builder] Thiếu CaseUIController (D2) — bỏ qua D3.");
            return;
        }
        if (controller.notebook != null)
            AddNotebookPicker(controller.notebook);
        controller.lockOverlay = BuildLockOverlay(root.transform, controller);
        controller.confrontation = BuildConfrontation(root.transform, controller, controller.notebook);
        AddSheetConfrontButton(campusPanel);
        AddHudConfrontButton(playPanel);
        AddAlignFeedback(playPanel);
    }

    /// <summary>
    /// Chữ số (mật mã, bộ đếm) dùng Noto Sans TC Bold (Pixelify đã bỏ): file PixelifySans-Regular.ttf cũ
    /// có glyph số lỗi (5 vẽ như chữ S, Z như số 2; qua TextMeshPro còn lật ngang 1 / 2 / 4 / 7).
    /// </summary>
    private static TextMeshProUGUI AddDigitText(Transform parent, string name, string text, float size) =>
        AddText(parent, name, Lbl(text), size, FontStyles.Normal); // nhãn: Noto Bold, tắt kerning (LCD có giãn chữ)

    // ---------- Màn Play: vòng 保持不動 + 「完成！」 ----------

    private static readonly Color DoneGlow = Hex("#FFD27A");
    private static readonly Color DoneShadow = Hex("#7A4A10");

    /// <summary>
    /// Vòng tiến độ trong viên 「保持不動…」 có sẵn (thêm con mới "Hold Ring", vòng xoay cũ chỉ bị ẩn lúc chạy) và lớp
    /// 「完成！」 + khung phát sáng ("Align Feedback", con cuối của màn Play). Script AlignFeedback chỉ đọc trạng thái.
    /// </summary>
    private static void AddAlignFeedback(GameObject playPanel)
    {
        var screen = playPanel.GetComponent<PlayScreen>();
        if (screen == null || screen.holdLabel == null)
        {
            Debug.LogWarning("[Builder] Không thấy PlayScreen / viên Hold — bỏ qua phản hồi 保持不動.");
            return;
        }

        var root = (RectTransform)CreateRect("Align Feedback", playPanel.transform).transform;
        Stretch(root);
        root.SetAsLastSibling();
        var fb = root.gameObject.AddComponent<AlignFeedback>();
        fb.playScreen = screen;

        // Vòng tiến độ: cùng chỗ / cỡ với vòng xoay cũ (18 × 18, cách mép trái 12).
        Transform hold = screen.holdLabel.transform;
        Transform spinner = hold.Find("Spinner");
        var ring = (RectTransform)CreateRect("Hold Ring", hold).transform;
        SetRect(ring, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12 + 9, 0), new Vector2(18, 18));
        Image track = AddImage(ring, "Track", _ring, ThemeToken.OnWarm);
        Stretch(track.rectTransform);
        track.gameObject.AddComponent<CanvasGroup>().alpha = 0.3f;
        Image fill = AddImage(ring, "Fill", _ring, ThemeToken.OnWarm);
        Stretch(fill.rectTransform);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Top;
        fill.fillClockwise = true;
        fill.fillAmount = 0f;
        fb.spinner = spinner != null ? spinner.gameObject : null;
        fb.holdRing = ring.gameObject;
        fb.holdRingFill = fill;

        // 「完成！」: chớp trắng toàn màn, khung sáng 4 cạnh + quầng, chữ lớn giữa màn.
        GameObject done = CreateRect("Done", root);
        Stretch((RectTransform)done.transform);

        Image flash = AddFixedImage(done.transform, "Flash", null, new Color(1f, 0.97f, 0.88f, 0.7f));
        Stretch(flash.rectTransform);

        GameObject frameGo = CreateRect("Frame", done.transform);
        Stretch((RectTransform)frameGo.transform);
        var frame = frameGo.AddComponent<CanvasGroup>();
        frame.blocksRaycasts = false;
        Image glow = AddFixedImage(frameGo.transform, "Glow", _edgeGlow, new Color(DoneGlow.r, DoneGlow.g, DoneGlow.b, 0.95f));
        glow.type = Image.Type.Sliced;
        glow.pixelsPerUnitMultiplier = FirstLightSpriteGenerator.EdgeGlowBorder / 70f;
        Stretch(glow.rectTransform);
        const float t = 7f;
        foreach ((string name, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax) in new[]
                 {
                     ("Line Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -t), Vector2.zero),
                     ("Line Bottom", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, t)),
                     ("Line Left", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, t), new Vector2(t, -t)),
                     ("Line Right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-t, t), new Vector2(0, -t)),
                 })
        {
            RectTransform line = AddFixedImage(frameGo.transform, name, null, DoneGlow).rectTransform;
            line.anchorMin = min;
            line.anchorMax = max;
            line.offsetMin = offMin;
            line.offsetMax = offMax;
        }

        var textRoot = (RectTransform)CreateRect("Done Text", done.transform).transform;
        Centered(textRoot, new Vector2(0, 40), new Vector2(320, 110));
        var doneGroup = textRoot.gameObject.AddComponent<CanvasGroup>();
        doneGroup.blocksRaycasts = false;
        TextMeshProUGUI shadow = UseBoldFont(AddText(textRoot, "Shadow", K("align_done"), 64, FontStyles.Normal));
        shadow.color = DoneShadow;
        shadow.textWrappingMode = TextWrappingModes.NoWrap;
        Centered(shadow.rectTransform, new Vector2(3, -4), new Vector2(320, 110));
        EnableAutoSize(shadow, 32, 64);
        TextMeshProUGUI text = UseBoldFont(AddText(textRoot, "Text", K("align_done"), 64, FontStyles.Normal));
        text.color = Color.white;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        Centered(text.rectTransform, Vector2.zero, new Vector2(320, 110));
        EnableAutoSize(text, 32, 64);

        done.SetActive(false);
        fb.doneRoot = done;
        fb.flash = flash;
        fb.frame = frame;
        fb.doneGroup = doneGroup;
        fb.doneText = textRoot;
    }

    // ---------- Sổ tay: chế độ chọn chứng cứ ----------

    private static void AddNotebookPicker(CaseNotebook nb)
    {
        // Canvas lồng (bình thường không override → vẽ như cũ); khi chọn chứng cứ thì nổi trên màn 對質.
        var canvas = nb.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = false;
        nb.gameObject.AddComponent<GraphicRaycaster>();
        nb.pickerCanvas = canvas;
        nb.pickerSortingOrder = NotebookPickerSortingOrder;

        nb.tabButtons.Clear();
        foreach (NotebookColor face in nb.tabFaces)
            nb.tabButtons.Add(face != null ? face.GetComponent<Button>() : null);

        if (nb.useButton != null)
        {
            Button present = NbButton(nb.useButton.transform.parent, "Present Button", K("nb_present"), 46, nb.PresentSelected,
                NotebookTone.Stamp, NotebookTone.Photo, 17);
            present.gameObject.SetActive(false);
            nb.presentButton = present.gameObject;
        }
    }

    // ---------- Bảng mật mã ----------

    private static CaseLockOverlay BuildLockOverlay(Transform root, CaseUIController controller)
    {
        GameObject holder = CreateRect("Case Lock Overlay", root);
        Stretch((RectTransform)holder.transform);
        var canvas = holder.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = LockSortingOrder;
        holder.AddComponent<GraphicRaycaster>();
        var lockUi = holder.AddComponent<CaseLockOverlay>();
        lockUi.controller = controller;

        GameObject overlay = CreateRect("Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);
        Image scrim = NbImage(overlay.transform, "Scrim", NotebookTone.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();

        // Tấm giấy dán băng dính (cùng chất liệu sổ tay).
        Image panel = NbRounded(safe.transform, "Panel", NotebookTone.Photo, 14, raycast: true);
        Centered(panel.rectTransform, new Vector2(0, 6), new Vector2(338, 600));
        AddTape(panel.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(110, 24), -3f);
        Transform p = panel.transform;

        TextMeshProUGUI title = NbText(p, "Title", K("lock_title"), 22, NotebookTone.Ink, hand: true);
        SetRect(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(240, 32));
        EnableAutoSize(title, 14, 22);

        Image close = NbRounded(p, "Close Button", NotebookTone.Tab, 10, raycast: true);
        SetRect(close.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -14), new Vector2(40, 40));
        var closeButton = close.gameObject.AddComponent<Button>();
        SetupButtonColors(closeButton, close);
        UnityEventTools.AddPersistentListener(closeButton.onClick, lockUi.Close);
        NbPixelIcon(close.transform, "X", ClosePixels, 2.5f, NotebookTone.Ink);

        // Hình phía trên: tủ ngăn kéo (khoá xoay) hoặc tủ trưng bày 展示櫃 ở 校史館 (bàn phím).
        var art = (RectTransform)CreateRect("Art", p).transform;
        SetRect(art, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(300, 172));

        GameObject drawer = CreateRect("Drawer Art", art);
        Stretch((RectTransform)drawer.transform);
        Image cabinet = AddFixedImage(drawer.transform, "Cabinet", CaseD3SpriteGenerator.Load(CaseD3SpriteGenerator.DrawerCabinetPath), Color.white);
        Centered(cabinet.rectTransform, Vector2.zero, new Vector2(48 * 4, 40 * 4));
        Image drawerShadow = AddFixedImage(cabinet.transform, "Drawer Shadow", null, new Color(0, 0, 0, 0.35f));
        Centered(drawerShadow.rectTransform, new Vector2(0, -36), new Vector2(140, 14));
        drawerShadow.gameObject.SetActive(false);
        Image front = AddFixedImage(cabinet.transform, "Drawer Front", CaseD3SpriteGenerator.Load(CaseD3SpriteGenerator.DrawerFrontPath), Color.white);
        // lỗ ngăn kéo trong ảnh tủ: x 8–39, y 14–27 (px gốc) → tâm lệch xuống 1 px so với tâm ảnh
        Centered(front.rectTransform, new Vector2(0, -4), new Vector2(32 * 4, 14 * 4));

        // Tủ trưng bày (giữ tên object "Locker Art" / "Body" / "Door" theo id lock_locker).
        GameObject locker = CreateRect("Locker Art", art);
        Stretch((RectTransform)locker.transform);
        Image body = AddFixedImage(locker.transform, "Body", CaseD3SpriteGenerator.Load(CaseD3SpriteGenerator.ShowcaseBodyPath), Color.white);
        Centered(body.rectTransform, Vector2.zero, new Vector2(40 * 3, 56 * 3));
        Image door = AddFixedImage(body.transform, "Door", CaseD3SpriteGenerator.Load(CaseD3SpriteGenerator.ShowcaseDoorPath), Color.white);
        // cửa kính: x 4–35, y 6–35 (px gốc, ảnh 40 × 56), bản lề bên trái → pivot (0, 0.5).
        // Mép trái: (4 − 20) × 3 = −48; tâm dọc: (28 − 21) × 3 = +21.
        SetRect(door.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-48, 21), new Vector2(32 * 3, 30 * 3));
        Image doorShade = AddFixedImage(door.transform, "Shade", null, new Color(0, 0, 0, 0));
        Stretch(doorShade.rectTransform);
        // Đèn trạng thái trên ổ khoá số ở chân đế, cạnh màn số: px gốc (23, 42.5) → ((23 − 20) × 3 + 1.5, (28 − 42.5) × 3).
        Image led = AddFixedImage(body.transform, "LED", _circle, Hex("#C8463B"));
        Centered(led.rectTransform, new Vector2(10.5f, -43.5f), new Vector2(6, 6));
        locker.SetActive(false);

        // Tờ ghi chú gợi ý (phủ lên hình khi bấm 「提示」).
        Image note = NbRounded(art, "Hint Note", NotebookTone.Paper, 6, raycast: true);
        Centered(note.rectTransform, new Vector2(0, -6), new Vector2(250, 120));
        note.rectTransform.localRotation = Quaternion.Euler(0, 0, 2f);
        AddTape(note.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(70, 18), -5f);
        var noteButton = note.gameObject.AddComponent<Button>();
        noteButton.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(noteButton.onClick, lockUi.ToggleHint);
        TextMeshProUGUI noteText = NbText(note.transform, "Text", K("lock_hint_default"), 16, NotebookTone.Ink, hand: true);
        Inset(noteText.rectTransform, 16);
        noteText.textWrappingMode = TextWrappingModes.Normal;
        EnableAutoSize(noteText, 11, 16);
        note.gameObject.SetActive(false);

        // Dòng báo lỗi / mở được.
        TextMeshProUGUI message = NbText(p, "Message", Lit(""), 17, NotebookTone.Stamp, hand: true);
        Object.DestroyImmediate(message.GetComponent<NotebookColor>()); // màu do CaseLockOverlay đặt
        SetRect(message.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -238), new Vector2(300, 28));
        EnableAutoSize(message, 12, 17);

        // ---- Khoá xoay ----
        var dialRoot = (RectTransform)CreateRect("Dial", p).transform;
        SetRect(dialRoot, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        dialRoot.offsetMin = new Vector2(16, 20);
        dialRoot.offsetMax = new Vector2(-16, -272);
        var dialBg = AddFixedRounded(dialRoot, "Frame", LockPanelDark, 14);
        SetRect(dialBg.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 222));
        var wheels = (RectTransform)CreateRect("Wheels", dialBg.transform).transform;
        Stretch(wheels);
        var wheelsLayout = wheels.gameObject.AddComponent<HorizontalLayoutGroup>();
        wheelsLayout.spacing = 10;
        wheelsLayout.childAlignment = TextAnchor.MiddleCenter;
        wheelsLayout.childControlWidth = wheelsLayout.childControlHeight = false;
        wheelsLayout.childForceExpandWidth = wheelsLayout.childForceExpandHeight = false;
        LockDialWheel wheel = BuildDialWheel(wheels);
        AddMenuButton(dialRoot, "Try Button", 54, PrimaryStyle, lockUi.Submit, K("lock_try"), 18, ThemeToken.BtnFg);
        var tryRect = (RectTransform)dialRoot.Find("Try Button");
        SetRect(tryRect, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(0, 54));

        // ---- Bàn phím két ----
        var keypadRoot = (RectTransform)CreateRect("Keypad", p).transform;
        SetRect(keypadRoot, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        keypadRoot.offsetMin = new Vector2(16, 20);
        keypadRoot.offsetMax = new Vector2(-16, -272);
        Image lcd = AddFixedRounded(keypadRoot, "Display", LcdBg, 10);
        SetRect(lcd.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 56));
        TextMeshProUGUI lcdText = AddDigitText(lcd.transform, "Digits", "_ _ _ _ _ _", 30);
        lcdText.color = LcdText;
        lcdText.textWrappingMode = TextWrappingModes.NoWrap;
        lcdText.characterSpacing = 6;
        Stretch(lcdText.rectTransform);
        var keys = (RectTransform)CreateRect("Keys", keypadRoot).transform;
        SetRect(keys, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        keys.offsetMin = new Vector2(0, 0);
        keys.offsetMax = new Vector2(0, -66);
        var grid = keys.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(82, 48);
        grid.spacing = new Vector2(8, 8);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.UpperCenter;
        foreach (string k in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "del", "0", "ok" })
        {
            bool digit = k.Length == 1;
            RaisedStyle style = k == "ok" ? SmallPrimaryStyle : SheetOutlineStyle;
            Button key = CreateRaisedButton(keys, "Key " + k, 48, style, null, out RectTransform content);
            if (digit)
                UnityEventTools.AddIntPersistentListener(key.onClick, lockUi.PressDigit, k[0] - '0');
            else
                UnityEventTools.AddPersistentListener(key.onClick, k == "ok" ? (UnityAction)lockUi.Submit : lockUi.Backspace);
            TextMeshProUGUI label = digit ? AddDigitText(content, "Label", k, 24)
                : UseBoldFont(AddText(content, "Label", K(k == "ok" ? "lock_confirm" : "lock_delete"), 15, FontStyles.Normal));
            Themed(label, k == "ok" ? ThemeToken.BtnFg : ThemeToken.Ink);
            Inset(label.rectTransform, 4);
            if (!digit) EnableAutoSize(label, 10, 15);
        }
        keypadRoot.gameObject.SetActive(false);

        // Nút 「提示」 (hiện sau 3 lần sai) — góc trái trên, đối xứng nút đóng.
        Button hint = NbButton(p, "Hint Button", K("lock_hint"), 40, lockUi.ToggleHint, NotebookTone.Highlight, NotebookTone.Ink, 15);
        SetRect((RectTransform)hint.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -14), new Vector2(62, 40));
        hint.gameObject.SetActive(false);

        lockUi.overlay = overlay;
        lockUi.panel = panel.rectTransform;
        lockUi.title = title.GetComponent<LocalizedText>();
        lockUi.message = message;
        lockUi.hintButton = hint.gameObject;
        lockUi.hintNote = note.gameObject;
        lockUi.hintText = noteText.GetComponent<LocalizedText>();
        lockUi.dialRoot = dialRoot.gameObject;
        lockUi.dialParent = wheels;
        lockUi.wheelTemplate = wheel;
        lockUi.wheelTemplateRoot = wheel.transform.parent.gameObject; // "Wheel Template" (▲ · cửa sổ · ▼)
        lockUi.drawerArt = drawer;
        lockUi.drawerFront = front.rectTransform;
        lockUi.drawerShadow = drawerShadow.gameObject;
        lockUi.keypadRoot = keypadRoot.gameObject;
        lockUi.display = lcdText;
        lockUi.lockerArt = locker;
        lockUi.lockerDoor = door.rectTransform;
        lockUi.lockerDoorShade = doorShade;
        lockUi.lockerInside = null; // lòng tủ vẽ sẵn trong ảnh thân tủ
        lockUi.ledLight = led;
        overlay.SetActive(false);
        return lockUi;
    }

    /// <summary>Bánh xe mẫu: ▲ · cửa sổ 5 ô số (vuốt dọc) · ▼. Nhân bản lúc chạy theo PasswordLock.length.</summary>
    private static LockDialWheel BuildDialWheel(Transform parent)
    {
        GameObject go = CreateRect("Wheel Template", parent);
        ((RectTransform)go.transform).sizeDelta = new Vector2(54, 206);

        Image window = AddFixedRounded(go.transform, "Window", LockWheelBg, 10);
        window.raycastTarget = true; // nhận vuốt
        SetRect(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 130));
        window.gameObject.AddComponent<RectMask2D>();
        Image band = AddFixedImage(window.transform, "Band", null, LockBand);
        Centered(band.rectTransform, Vector2.zero, new Vector2(54, 44));
        var wheel = window.gameObject.AddComponent<LockDialWheel>();
        var slots = new List<TMP_Text>();
        for (int i = 0; i < 5; i++)
        {
            TextMeshProUGUI t = AddDigitText(window.transform, "Digit " + i, "0", 32);
            t.color = LockDigit;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Centered(t.rectTransform, new Vector2(0, (2 - i) * 46f), new Vector2(54, 46));
            slots.Add(t);
        }
        wheel.slots = slots.ToArray();
        wheel.step = 46f;
        // bóng mờ trên / dưới cho cảm giác trụ tròn
        Image shadeTop = AddFixedImage(window.transform, "Shade Top", null, new Color(0, 0, 0, 0.35f));
        SetRect(shadeTop.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 22));
        Image shadeBottom = AddFixedImage(window.transform, "Shade Bottom", null, new Color(0, 0, 0, 0.35f));
        SetRect(shadeBottom.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 22));

        Button up = AddFixedArrowButton(go.transform, "Up", D3ArrowUpPixels, wheel.Up);
        SetRect((RectTransform)up.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(54, 34));
        Button down = AddFixedArrowButton(go.transform, "Down", D3ArrowDownPixels, wheel.Down);
        SetRect((RectTransform)down.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(54, 34));
        return wheel;
    }

    private static Button AddFixedArrowButton(Transform parent, string name, string[] pixels, UnityAction action)
    {
        Image face = AddFixedRounded(parent, name, LockWheelBg, 8);
        face.raycastTarget = true;
        var button = face.gameObject.AddComponent<Button>();
        SetupButtonColors(button, face);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        BuildPixelIconFixed(face.transform, "Arrow", pixels, 3f, LockDigit);
        return button;
    }

    // ---------- Màn 對質 ----------

    private static CaseConfrontationScreen BuildConfrontation(Transform root, CaseUIController controller, CaseNotebook notebook)
    {
        GameObject holder = CreateRect("Case Confrontation", root);
        Stretch((RectTransform)holder.transform);
        var canvas = holder.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = ConfrontSortingOrder;
        holder.AddComponent<GraphicRaycaster>();
        var screen = holder.AddComponent<CaseConfrontationScreen>();
        screen.controller = controller;
        screen.notebook = notebook;

        GameObject overlay = CreateRect("Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);

        // Nền đen chặn chạm; chạm vào khoảng trống = chạm hộp thoại.
        Image backdrop = AddFixedImage(overlay.transform, "Backdrop", null, Color.black, raycast: true);
        Stretch(backdrop.rectTransform);
        var backdropButton = backdrop.gameObject.AddComponent<Button>();
        backdropButton.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(backdropButton.onClick, screen.OnDialogTapped);

        // Sân khấu (rung khi 「異議！」): nền quảng trường trước thư viện + chân dung (object giữ tên "Classroom").
        var stage = (RectTransform)CreateRect("Stage", overlay.transform).transform;
        Stretch(stage);
        Image bg = AddFixedImage(stage, "Classroom", CaseRealPortraits.PlazaLight, Color.white);
        Centered(bg.rectTransform, Vector2.zero, new Vector2(390, 844));
        var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = 96f / 200f;
        Image vignette = AddFixedImage(stage, "Dim", null, new Color(0, 0, 0, 0.32f)); // nền mờ + tối: ảnh nhân vật nổi lên
        Stretch(vignette.rectTransform);

        Image portrait = AddFixedImage(stage, "Portrait", CaseRealPortraits.ChenPreview, Color.white);
        portrait.preserveAspect = true;
        SetRect(portrait.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0), new Vector2(0, -150), new Vector2(32 * 8, 36 * 8));

        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();
        Transform s = safe.transform;

        // D4: dải nền đặc phía sau (mây pixel của nền không lọt vào sau hàng tiêu đề).
        AddHeaderBand(s, 102);
        // Hàng trên: 「對質」 + tên nghi phạm · 可信度 · nút đóng.
        Image top = AddFixedRounded(s, "Top Bar", TopBarBg, 14);
        SetRect(top.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(-24, 84));
        TextMeshProUGUI title = UseBoldFont(AddText(top.transform, "Title", K("confront_title"), 15, FontStyles.Normal));
        title.color = SpeakerBg;
        title.alignment = TextAlignmentOptions.TopLeft;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(14, -4), new Vector2(-70, 23));
        TextMeshProUGUI name = UseBoldFont(AddText(top.transform, "Suspect Name", Lit("陳學長"), 20, FontStyles.Normal));
        name.color = DialogText;
        name.alignment = TextAlignmentOptions.TopLeft;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(14, -26), new Vector2(-70, 26));
        EnableAutoSize(name, 14, 20);

        var credRow = (RectTransform)CreateRect("Credibility", top.transform).transform;
        SetRect(credRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(14, 8), new Vector2(-28, 22));
        TextMeshProUGUI credLabel = AddText(credRow, "Label", K("confront_credibility"), 12, FontStyles.Normal);
        credLabel.color = DialogText;
        credLabel.alignment = TextAlignmentOptions.MidlineLeft;
        credLabel.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(credLabel.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(76, 0));
        EnableAutoSize(credLabel, 8, 12);
        for (int i = 0; i < 5; i++)
        {
            Image outer = AddFixedImage(credRow, "Pip " + i, null, DialogBorder);
            SetRect(outer.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(80 + i * 24, 0), new Vector2(18, 18));
            Image inner = AddFixedImage(outer.transform, "Fill", null, SpeakerBg);
            Inset(inner.rectTransform, 3);
            screen.credibilityPips.Add(inner);
        }
        PillFit replay = AddLabelPill(credRow, "Replay Tag", K("confront_replay_tag"), ThemeToken.Pale, ThemeToken.Ink, 11, bold: true,
            padding: new Vector2(8, 2), radius: 6, anchor: new Vector2(1, 0.5f), pivot: new Vector2(1, 0.5f), position: Vector2.zero);
        replay.gameObject.SetActive(false);

        Button close = AddFixedArrowlessClose(top.transform, screen.Close);
        SetRect((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(40, 40));

        // Thanh 證詞 n/N với ◀ ▶ (ngay trên hộp thoại).
        const float dialogBottom = 104f, dialogHeight = 168f;
        var bar = (RectTransform)CreateRect("Testimony Bar", s).transform;
        SetRect(bar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, dialogBottom + dialogHeight + 12), new Vector2(-24, 44));
        Button prev = AddFixedArrowButton(bar, "Prev", D3ArrowLeftPixels, screen.PreviousStatement);
        SetRect((RectTransform)prev.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(52, 44));
        Button next = AddFixedArrowButton(bar, "Next", D3ArrowRightPixels, screen.NextStatement);
        SetRect((RectTransform)next.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(52, 44));
        Image barPill = AddFixedRounded(bar, "Label Pill", TopBarBg, 12);
        SetRect(barPill.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 40));
        TextMeshProUGUI barText = UseBoldFont(AddText(barPill.transform, "Text", Lit("1/5"), 17, FontStyles.Normal));
        barText.color = SpeakerBg;
        Stretch(barText.rectTransform);
        EnableAutoSize(barText, 11, 17);
        bar.gameObject.SetActive(false);

        // Hộp thoại.
        Image box = AddFixedRounded(s, "Dialog Box", DialogBorder, 16);
        box.raycastTarget = true;
        SetRect(box.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, dialogBottom), new Vector2(-24, dialogHeight));
        var boxButton = box.gameObject.AddComponent<Button>();
        boxButton.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(boxButton.onClick, screen.OnDialogTapped);
        Image boxFill = AddFixedRounded(box.transform, "Fill", DialogBg, 14);
        Inset(boxFill.rectTransform, 2.5f);
        TextMeshProUGUI dialog = AddText(boxFill.transform, "Text", Lit(""), 17, FontStyles.Normal);
        dialog.color = DialogText;
        dialog.alignment = TextAlignmentOptions.TopLeft;
        dialog.textWrappingMode = TextWrappingModes.Normal;
        dialog.lineSpacing = 8;
        Stretch(dialog.rectTransform);
        dialog.rectTransform.offsetMin = new Vector2(18, 26);
        dialog.rectTransform.offsetMax = new Vector2(-18, -26);
        EnableAutoSize(dialog, 12, 17);
        GameObject mark = BuildPixelIconFixed(boxFill.transform, "Continue", D3ArrowDownPixels, 2.5f, SpeakerBg);
        var markRect = (RectTransform)mark.transform;
        markRect.anchorMin = markRect.anchorMax = new Vector2(1, 0);
        markRect.anchoredPosition = new Vector2(-22, 16);
        mark.SetActive(false);

        Image tag = AddFixedRounded(box.transform, "Speaker Tag", SpeakerBg, 8);
        SetRect(tag.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(120, 30));
        TextMeshProUGUI speaker = UseBoldFont(AddText(tag.transform, "Name", Lit("陳學長"), 15, FontStyles.Normal));
        speaker.color = SpeakerText;
        speaker.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(speaker.rectTransform);
        var speakerFit = tag.gameObject.AddComponent<PillFit>();
        speakerFit.text = speaker;
        speakerFit.padding = new Vector2(14, 4);
        speakerFit.fitHeight = false;
        speakerFit.minWidth = 72;
        speakerFit.Fit();

        // 追問 · 出示證據
        var actions = (RectTransform)CreateRect("Actions", s).transform;
        SetRect(actions, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(-24, 60));
        var actionLayout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        actionLayout.spacing = 12;
        actionLayout.childControlWidth = actionLayout.childControlHeight = true;
        actionLayout.childForceExpandWidth = actionLayout.childForceExpandHeight = true;
        AddMenuButton(actions, "Press Button", 56, SheetOutlineStyle, screen.Press, K("confront_press"), 18, ThemeToken.Ink);
        AddMenuButton(actions, "Present Button", 56, PrimaryStyle, screen.Present, K("confront_present"), 18, ThemeToken.BtnFg);
        actions.gameObject.SetActive(false);

        // 「異議！」
        GameObject flash = AddFixedImage(overlay.transform, "Flash", null, new Color(1, 1, 1, 0.85f)).gameObject;
        Stretch((RectTransform)flash.transform);
        flash.SetActive(false);
        var objection = (RectTransform)CreateRect("Objection", overlay.transform).transform;
        Centered(objection, new Vector2(0, 90), new Vector2(340, 140));
        var objectionGroup = objection.gameObject.AddComponent<CanvasGroup>();
        objectionGroup.blocksRaycasts = false;
        foreach ((float angle, Vector2 size, Color color) in new[]
                 {
                     (14f, new Vector2(300, 96), ObjectionDark), (-8f, new Vector2(320, 104), ObjectionRed), (4f, new Vector2(290, 88), ObjectionRed),
                 })
        {
            Image burst = AddFixedImage(objection, "Burst", null, color);
            Centered(burst.rectTransform, Vector2.zero, size);
            burst.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        }
        TextMeshProUGUI objShadow = UseBoldFont(AddText(objection, "Shadow", K("confront_objection"), 56, FontStyles.Normal));
        objShadow.color = ObjectionDark;
        objShadow.textWrappingMode = TextWrappingModes.NoWrap;
        Centered(objShadow.rectTransform, new Vector2(4, -5), new Vector2(320, 110));
        EnableAutoSize(objShadow, 30, 56);
        TextMeshProUGUI objText = UseBoldFont(AddText(objection, "Text", K("confront_objection"), 56, FontStyles.Normal));
        objText.color = Color.white;
        objText.textWrappingMode = TextWrappingModes.NoWrap;
        Centered(objText.rectTransform, Vector2.zero, new Vector2(320, 110));
        EnableAutoSize(objText, 30, 56);
        objection.gameObject.SetActive(false);

        // 「重新整理思緒」
        Image banner = AddFixedImage(overlay.transform, "Reset Banner", null, new Color(0.07f, 0.09f, 0.16f, 0.94f), raycast: true);
        SetRect(banner.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(0, 92));
        Image bannerLine = AddFixedImage(banner.transform, "Line", null, SpeakerBg);
        SetRect(bannerLine.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 3));
        TextMeshProUGUI bannerText = UseBoldFont(AddText(banner.transform, "Text", K("confront_reset"), 22, FontStyles.Normal));
        bannerText.color = DialogText;
        Inset(bannerText.rectTransform, 16);
        EnableAutoSize(bannerText, 14, 22);
        banner.gameObject.SetActive(false);

        // Thẻ kết quả (giấy sổ tay).
        GameObject result = BuildConfrontResult(s, screen, out TextMeshProUGUI resultBody, out TextMeshProUGUI resultStatement,
            out Image resultIcon, out TextMeshProUGUI resultName);

        screen.overlay = overlay;
        screen.stage = stage;
        screen.closeButton = close.gameObject;
        screen.background = bg;
        screen.backgroundLight = CaseRealPortraits.PlazaLight;
        screen.backgroundDark = CaseRealPortraits.PlazaDark;
        screen.portrait = portrait;
        screen.portraitRect = portrait.rectTransform;
        AddPortraitFit(portrait, box.rectTransform, top.rectTransform);
        screen.suspectName = name;
        screen.replayTag = replay;
        screen.testimonyBar = bar.gameObject;
        screen.testimonyLabel = barText;
        screen.speakerTag = tag.gameObject;
        screen.speakerName = speaker;
        screen.speakerFit = speakerFit;
        screen.dialogText = dialog;
        screen.continueMark = mark;
        screen.actionRow = actions.gameObject;
        screen.objection = objection;
        screen.objectionText = objText;
        screen.objectionGroup = objectionGroup;
        screen.flash = flash;
        screen.resetBanner = banner.gameObject;
        screen.resetText = bannerText;
        screen.resultCard = result;
        screen.resultBody = resultBody;
        screen.resultStatement = resultStatement;
        screen.resultEvidenceIcon = resultIcon;
        screen.resultEvidenceName = resultName;
        overlay.SetActive(false);
        return screen;
    }

    private static Button AddFixedArrowlessClose(Transform parent, UnityAction action)
    {
        Image face = AddFixedRounded(parent, "Close Button", new Color(1, 1, 1, 0.12f), 10);
        face.raycastTarget = true;
        var button = face.gameObject.AddComponent<Button>();
        SetupButtonColors(button, face);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        BuildPixelIconFixed(face.transform, "X", ClosePixels, 2.5f, DialogText);
        return button;
    }

    private static GameObject BuildConfrontResult(Transform safe, CaseConfrontationScreen screen, out TextMeshProUGUI body,
        out TextMeshProUGUI statement, out Image icon, out TextMeshProUGUI evidenceName)
    {
        Image scrim = NbImage(safe, "Result", NotebookTone.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        scrim.rectTransform.offsetMin = new Vector2(-400, -400); // phủ cả vùng tai thỏ
        scrim.rectTransform.offsetMax = new Vector2(400, 400);

        Image paper = NbRounded(scrim.transform, "Card", NotebookTone.Photo, 8, raycast: true);
        Centered(paper.rectTransform, Vector2.zero, new Vector2(318, 0));
        AddColumnLayout(paper.gameObject, new RectOffset(22, 22, 26, 20), 10);
        paper.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        AddTape(paper.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(96, 24), 3f);

        RectTransform stampRow = AddFixedRow(paper.transform, "Stamp Row", 34);
        PillFit stamp = NbStamp(stampRow, "Stamp", K("confront_result_title"), NotebookTone.Stamp, 18, out _, out _);
        SetRect((RectTransform)stamp.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        stamp.transform.localRotation = Quaternion.Euler(0, 0, -4f);
        stamp.Fit();

        body = NbColumnText(paper.transform, "Body", Lit(""), 15, NotebookTone.Ink);
        body.lineSpacing = 6;
        NbColumnText(paper.transform, "Statement Label", K("confront_result_statement"), 12, NotebookTone.Sub, hand: true);
        statement = NbColumnText(paper.transform, "Statement", Lit(""), 14, NotebookTone.Stamp, hand: true);
        statement.fontStyle = FontStyles.Strikethrough;

        RectTransform evRow = AddFixedRow(paper.transform, "Evidence Row", 64);
        Image frame = NbRounded(evRow, "Frame", NotebookTone.Paper, 4);
        SetRect(frame.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(60, 60));
        icon = AddClueIcon(frame.transform, 44).icon;
        evidenceName = NbText(evRow, "Name", Lit(""), 17, NotebookTone.Ink, hand: true);
        evidenceName.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(evidenceName.rectTransform);
        evidenceName.rectTransform.offsetMin = new Vector2(72, 0);
        EnableAutoSize(evidenceName, 11, 17);

        TextMeshProUGUI next = NbColumnText(paper.transform, "Next", K("confront_next"), 15, NotebookTone.Highlight, hand: true);
        next.fontStyle = FontStyles.Bold;
        AddSpacer(paper.transform, 4);
        // Nút chính: lần đầu 「好，出發！」 (→ 指認), xem lại 「關閉」 — chữ đổi lúc chạy (resultActionLabel).
        CreateRaisedButton(paper.transform, "Close Button", 52, PrimaryStyle, screen.OnResultAction, out RectTransform actionContent);
        TextMeshProUGUI actionLabel = UseBoldFont(AddText(actionContent, "Label", K("confront_go_accuse"), 17, FontStyles.Normal));
        Themed(actionLabel, ThemeToken.BtnFg);
        Inset(actionLabel.rectTransform, 10);
        EnableAutoSize(actionLabel, 12, 17);
        screen.resultActionLabel = actionLabel.GetComponent<LocalizedText>();
        AddCardDismiss(paper.transform, screen.Close);

        scrim.gameObject.SetActive(false);
        return scrim.gameObject;
    }

    /// <summary>Nút X ở góc phải trên thẻ kết quả (đóng mà không đi tiếp), nằm ngoài bố cục cột của thẻ.</summary>
    private static void AddCardDismiss(Transform card, UnityAction action)
    {
        Image x = NbRounded(card, "Dismiss Button", NotebookTone.Tab, 10, raycast: true);
        x.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        SetRect(x.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(36, 36));
        var button = x.gameObject.AddComponent<Button>();
        SetupButtonColors(button, x);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        NbPixelIcon(x.transform, "X", ClosePixels, 2.2f, NotebookTone.Ink);
    }

    // ---------- Nút 「開始對質」 ----------

    private static void AddSheetConfrontButton(GameObject campusPanel)
    {
        SpotSheet sheet = campusPanel.GetComponentInChildren<SpotSheet>(true);
        CampusMapScreen screen = campusPanel.GetComponent<CampusMapScreen>();
        if (sheet == null || sheet.panel == null || screen == null)
        {
            Debug.LogWarning("[Builder] Không thấy SpotSheet / CampusMapScreen — bỏ qua nút 開始對質 trong sheet.");
            return;
        }
        Button button = CreateRaisedButton(sheet.panel, "Confront Action", 56, PrimaryStyle, screen.OnSheetConfront, out RectTransform content);
        TextMeshProUGUI label = UseBoldFont(AddText(content, "Label", K("confront_start"), 18, FontStyles.Normal));
        Themed(label, ThemeToken.BtnFg);
        Inset(label.rectTransform, 10);
        EnableAutoSize(label, 13, 18);
        if (sheet.primaryAction?.root != null)
            button.transform.SetSiblingIndex(sheet.primaryAction.root.transform.GetSiblingIndex());
        button.gameObject.SetActive(false);
        sheet.confrontAction = new SpotSheet.ActionButton { root = button.gameObject, label = label.GetComponent<LocalizedText>() };
    }

    private static void AddHudConfrontButton(GameObject playPanel)
    {
        CaseHud hud = playPanel.GetComponentInChildren<CaseHud>(true);
        if (hud == null || hud.content == null)
        {
            Debug.LogWarning("[Builder] Không thấy Case Scan HUD — bỏ qua nút 開始對質 trên màn Play.");
            return;
        }
        Button button = AddFlatButton(hud.content.transform, "Confront Button", ThemeToken.Warm, 16, hud.StartConfrontation);
        var rect = (RectTransform)button.transform;
        SetRect(rect, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, HudBottom), new Vector2(150, HudButtonSize));
        TextMeshProUGUI label = UseBoldFont(AddText(rect, "Label", K("confront_start"), 16, FontStyles.Normal));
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
        hud.confrontButton = button.gameObject;
        hud.confrontLabel = label.GetComponent<LocalizedText>();
        hud.confrontFit = fit;
    }

    // ---------- Debug (thẻ Case Debug ở Cài đặt) ----------

    private static void AddCaseDebugD3(RectTransform debugCard, CaseDebugPanel debug)
    {
        AddColumnText(debugCard, Lit("D3：對質 Confrontation"), 12, ThemeToken.Sub);
        var actions = new List<(string label, UnityAction action)>
        {
            ("開始對質 陳學長 Start confrontation: Chen", debug.StartChenConfrontation),
        };
        foreach ((string label, UnityAction action) in actions)
            BuildDashedButton(debugCard, "D3 " + label, 40, action, Lit(label), out _);
    }
}
#endif
