#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Phần D — 紅樓失竊案, đợt D2: HUD quét AR (màn Play), thẻ manh mối, 偵探筆記本 (thay tab Bộ sưu tập), nút debug giả lập B.
/// Được Build() trong AnamorphARUIFlowBuilder.cs gọi qua BuildCaseD2(); dùng chung helper dựng UI ở file đó.
/// Không đổi tên / không xoá object con có sẵn (override của TestScene_UI_Integration trỏ theo đường dẫn tên).
/// </summary>
public static partial class AnamorphARUIFlowBuilder
{
    private static TMP_FontAsset _handFont; // LXGW WenKai TC Bold — chữ kiểu viết tay của sổ tay

    // Vị trí HUD quét trên màn Play (khung 390 × 844, đo từ prefab — xem UI_Handoff_A.md mục 11.6):
    //   hàng trên 16–64 · thanh mục tiêu: đầy đủ 72–116 (cả bề ngang), thu nhỏ 77–111 (trái, x 20 – ~110) ·
    //   "%" 132–180 (giữa, x 155–235) · "Giữ yên" 192–223 ·
    //   mũi tên gợi ý: tâm + (40, 70), 64 × 64; câu gợi ý: tâm − 20 → − 49 · Prototype Slider: đáy 24–102.
    private const float HudCounterTop = 124f;   // viên đếm của địa điểm (ghim + 2/4): trái, ngay dưới viên mục tiêu
                                                // (cách thanh đầy đủ 8, viên nhỏ 13; x 20 – ~100, không chạm "%")
    private const float HudFinderY = -20f;      // khung ngắm: tâm màn − 20 (ẩn khi lớp gợi ý hướng bật)
    private const float HudFinderSize = 220f;
    private const float HudHintY = -140f;       // câu gợi ý / tên vật: dưới khung ngắm
    private const float HudBottom = 114f;       // thanh đang cầm + nút sổ: trên Prototype Slider (102) 12 px
    private const float HudButtonSize = 52f;

    // Ghim địa điểm 8 × 8 (cùng cỡ kính lúp) — viên đếm manh mối của địa điểm trên HUD.
    private static readonly string[] LocationPinPixels =
    {
        "..KKKK..",
        ".KKKKKK.",
        "KKK..KKK",
        "KKK..KKK",
        ".KKKKKK.",
        "..KKKK..",
        "...KK...",
        "...KK...",
    };

    // Ổ khoá X (đóng sổ) — K = mực.
    private static readonly string[] ClosePixels =
    {
        "K....K", ".K..K.", "..KK..", "..KK..", ".K..K.", "K....K",
    };

    // Chân dung tạm (pixel) cho nghi phạm chưa có sprite.
    private static readonly string[] PortraitPixels =
    {
        "...HHHH...", "..HHHHHH..", "..HSSSSH..", "..SESSES..", "..SSSSSS..", "...SMMS...",
        "....SS....", "..CCCCCC..", ".CCCCCCCC.", ".CCCCCCCC.",
    };

    private static readonly Dictionary<char, Color> PortraitColors = new Dictionary<char, Color>
    {
        { 'H', Hex("#3A2A22") }, { 'S', Hex("#D9B99B") }, { 'E', Hex("#2B2B36") },
        { 'M', Hex("#A0645A") }, { 'C', Hex("#6B7080") },
    };

    // ======================================================================

    /// <summary>Dựng toàn bộ D2 và nối vào các màn đã có. Gọi sau khi dựng các màn, TRƯỚC BuildBottomNav.</summary>
    private static void BuildCaseD2(GameObject root, AnamorphARUIFlow flow, CampusSpots spots, CaseScenario scenario,
        GameObject playPanel, GameObject collectionPanel, GameObject campusPanel)
    {
        CaseIconGenerator.Generate(scenario);
        _handFont = FirstLightFontTools.HandwrittenFont;
        if (_handFont == null)
        {
            Debug.LogWarning("[Builder] Không thấy LXGW WenKai TC Bold — chữ viết tay của sổ tay dùng Noto Bold.");
            _handFont = _boldFont;
        }

        var controller = root.AddComponent<CaseUIController>();
        controller.flow = flow;

        // HUD quét trên màn Play (con mới cuối SafeArea).
        var play = playPanel.GetComponent<PlayScreen>();
        BuildCaseScanHud(playPanel.transform.Find("SafeArea"), flow, play != null ? play.hintLayer : null);

        // Sổ tay (con root, nằm trên các màn, dưới thanh dưới).
        var collection = collectionPanel.GetComponent<CollectionScreen>();
        CaseNotebook notebook = BuildCaseNotebook(root.transform, flow, spots,
            campusPanel.GetComponent<CampusMapScreen>(), collection != null ? collection.renameDialog : null);
        controller.notebook = notebook;
        if (collection != null)
        {
            collection.notebook = notebook;
            Transform legacy = collectionPanel.transform.Find("SafeArea/Scroll");
            collection.legacyContent = legacy != null ? legacy.gameObject : null;
        }

        // Thẻ manh mối (Canvas riêng trên mọi thứ).
        controller.clueCard = BuildClueCardOverlay(root.transform, controller);
    }

    /// <summary>Gọi sau BuildBottomNav: nối mục 筆記本 trên thanh dưới làm đích bay của thẻ.</summary>
    private static void ConnectCaseNav(GameObject root)
    {
        var controller = root.GetComponent<CaseUIController>();
        if (controller == null)
            return;
        controller.navNotebookTarget = root.transform.Find("Bottom Nav/SafeArea/Bar/Tabs/Collection Tab/Icon") as RectTransform;
        Transform bar = root.transform.Find("Bottom Nav/SafeArea/Bar");
        controller.navBar = bar != null ? bar.gameObject : null;
        if (controller.navNotebookTarget == null)
            Debug.LogWarning("[Builder] Không thấy Bottom Nav/…/Collection Tab/Icon — thẻ manh mối sẽ không bay vào thanh dưới.");
    }

    // ---------- Helper riêng sổ tay (màu giấy NotebookColor) ----------

    private static Image NbImage(Transform parent, string name, NotebookTone tone, Sprite sprite = null, bool raycast = false)
    {
        Image image = AddFixedImage(parent, name, sprite, NotebookColor.Get(tone, false), raycast);
        image.gameObject.AddComponent<NotebookColor>().tone = tone;
        return image;
    }

    private static Image NbRounded(Transform parent, string name, NotebookTone tone, float radius, bool raycast = false)
    {
        Image image = NbImage(parent, name, tone, null, raycast);
        MakeRounded(image, radius);
        return image;
    }

    private static TextMeshProUGUI NbText(Transform parent, string name, TextSpec spec, float size, NotebookTone tone,
        bool hand = false)
    {
        TextMeshProUGUI text = AddText(parent, name, spec, size, FontStyles.Normal);
        if (hand && _handFont != null)
            text.font = _handFont;
        text.color = NotebookColor.Get(tone, false);
        text.gameObject.AddComponent<NotebookColor>().tone = tone;
        return text;
    }

    private static TextMeshProUGUI NbColumnText(Transform column, string name, TextSpec spec, float size, NotebookTone tone,
        bool hand = false)
    {
        TextMeshProUGUI text = NbText(column, name, spec, size, tone, hand);
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    /// <summary>Con dấu / nhãn viền (vd 關鍵證據): viền + chữ cùng màu <paramref name="tone"/>, lòng màu thẻ.</summary>
    private static PillFit NbStamp(Transform parent, string name, TextSpec text, NotebookTone tone, float size,
        out NotebookColor border, out NotebookColor label)
    {
        Image outer = NbRounded(parent, name, tone, 6);
        Image inner = NbRounded(outer.transform, "Fill", NotebookTone.Photo, 5);
        Inset(inner.rectTransform, 1.5f);
        TextMeshProUGUI t = NbText(outer.transform, "Text", text, size, tone, hand: true);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(t.rectTransform);
        var fit = outer.gameObject.AddComponent<PillFit>();
        fit.text = t;
        fit.padding = new Vector2(8, 3);
        fit.Fit();
        border = outer.GetComponent<NotebookColor>();
        label = t.GetComponent<NotebookColor>();
        return fit;
    }

    private static Button NbButton(Transform parent, string name, TextSpec text, float height, UnityAction action,
        NotebookTone face, NotebookTone textTone, float fontSize = 15)
    {
        Image image = NbRounded(parent, name, face, 12, raycast: true);
        var layout = image.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;
        var button = image.gameObject.AddComponent<Button>();
        SetupButtonColors(button, image);
        if (action != null)
            UnityEventTools.AddPersistentListener(button.onClick, action);
        TextMeshProUGUI label = NbText(image.transform, "Label", text, fontSize, textTone, hand: true);
        Inset(label.rectTransform, 6);
        EnableAutoSize(label, 10, fontSize);
        return button;
    }

    private static GameObject NbPixelIcon(Transform parent, string name, string[] rows, float cell, NotebookTone tone)
    {
        GameObject go = CreateRect(name, parent);
        int cols = rows[0].Length;
        Centered((RectTransform)go.transform, Vector2.zero, new Vector2(cols * cell, rows.Length * cell));
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
            {
                if (rows[r][c] == '.')
                    continue;
                Image px = NbImage(go.transform, $"px {r},{c}", tone);
                SetRect(px.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(c * cell, -r * cell), new Vector2(cell, cell));
            }
        return go;
    }

    /// <summary>Ô ảnh vuông chứa icon manh mối (preserveAspect) + kính lúp pixel dự phòng khi chưa có sprite.</summary>
    private static (Image icon, GameObject fallback) AddClueIcon(Transform parent, float size)
    {
        Image icon = AddFixedImage(parent, "Icon", null, Color.white);
        icon.preserveAspect = true;
        Centered(icon.rectTransform, Vector2.zero, new Vector2(size, size));
        GameObject fallback = BuildPixelIcon(parent, "Icon Fallback", MagnifierPixels, size / 10f);
        fallback.SetActive(false);
        return (icon, fallback);
    }

    private static ScrollRect AddScroll(Transform parent, string name, bool horizontal, out RectTransform content)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(ScrollRect));
        go.transform.SetParent(parent, false);
        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewportGo.transform.SetParent(go.transform, false);
        var viewport = (RectTransform)viewportGo.transform;
        Stretch(viewport);
        viewportGo.GetComponent<Image>().color = new Color(0, 0, 0, 0);
        content = (RectTransform)CreateRect("Content", viewport).transform;
        var scroll = go.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = horizontal;
        scroll.vertical = !horizontal;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;
        if (horizontal)
        {
            content.anchorMin = new Vector2(0, 0);
            content.anchorMax = new Vector2(0, 1);
            content.pivot = new Vector2(0, 0.5f);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
        else
        {
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
        return scroll;
    }

    private static VerticalLayoutGroup AddColumnLayout(GameObject go, RectOffset padding, float spacing)
    {
        var layout = go.AddComponent<VerticalLayoutGroup>();
        layout.padding = padding;
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    private static void AddTape(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, float angle)
    {
        Image tape = NbImage(parent, "Tape", NotebookTone.Tape);
        SetRect(tape.rectTransform, anchor, anchor, new Vector2(0.5f, 0.5f), position, size);
        tape.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        var ignore = tape.gameObject.AddComponent<LayoutElement>();
        ignore.ignoreLayout = true;
    }

    // ---------- HUD quét AR (màn Play) ----------

    private static void BuildCaseScanHud(Transform safe, AnamorphARUIFlow flow, GameObject playHintLayer)
    {
        GameObject holder = CreateRect("Case Scan HUD", safe);
        Stretch((RectTransform)holder.transform);
        var hud = holder.AddComponent<CaseHud>();
        hud.flow = flow;
        hud.playHintLayer = playHintLayer;
        hud.idleSize = HudFinderSize;
        hud.lockedSize = 168f;

        GameObject content = CreateRect("Content", holder.transform);
        Stretch((RectTransform)content.transform);
        hud.content = content;

        // Khung ngắm: 4 góc chữ L kiểu pixel (2 thanh 26 × 5 + ô bậc 5 × 5), màu Card → Warm khi khoá.
        var finder = (RectTransform)CreateRect("Viewfinder", content.transform).transform;
        Centered(finder, new Vector2(0, HudFinderY), new Vector2(HudFinderSize, HudFinderSize));
        hud.viewfinder = finder;
        (string name, Vector2 anchor, Vector2 dir)[] corners =
        {
            ("Corner TL", new Vector2(0, 1), new Vector2(1, -1)),
            ("Corner TR", new Vector2(1, 1), new Vector2(-1, -1)),
            ("Corner BL", new Vector2(0, 0), new Vector2(1, 1)),
            ("Corner BR", new Vector2(1, 0), new Vector2(-1, 1)),
        };
        foreach ((string name, Vector2 anchor, Vector2 dir) in corners)
        {
            var corner = (RectTransform)CreateRect(name, finder).transform;
            SetRect(corner, anchor, anchor, anchor, Vector2.zero, new Vector2(30, 30));
            Vector2 pivot = anchor;
            Image h = AddImage(corner, "H", null, ThemeToken.Card);
            SetRect(h.rectTransform, anchor, anchor, pivot, Vector2.zero, new Vector2(30, 5));
            Image v = AddImage(corner, "V", null, ThemeToken.Card);
            SetRect(v.rectTransform, anchor, anchor, pivot, Vector2.zero, new Vector2(5, 30));
            Image step = AddImage(corner, "Step", null, ThemeToken.Card);
            SetRect(step.rectTransform, anchor, anchor, pivot, new Vector2(dir.x * 5, dir.y * 5), new Vector2(5, 5));
            foreach (Image img in new[] { h, v, step })
            {
                Object.DestroyImmediate(img.GetComponent<ThemeColor>()); // CaseHud tô màu mỗi frame
                hud.cornerGraphics.Add(img);
            }
        }
        // Chấm giữa khung.
        Image dot = AddImage(finder, "Center", _circle, ThemeToken.Card);
        Centered(dot.rectTransform, Vector2.zero, new Vector2(6, 6));
        Object.DestroyImmediate(dot.GetComponent<ThemeColor>());
        hud.cornerGraphics.Add(dot);

        // Câu gợi ý (theo địa điểm) và tên vật đang ngắm — cùng vị trí dưới khung.
        PillFit hint = AddLabelPill(content.transform, "Scan Hint", K("scan_hint_default"), ThemeToken.Pale, ThemeToken.Ink, 14,
            bold: true, padding: new Vector2(14, 6), radius: 12,
            anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 1), position: new Vector2(0, HudHintY));
        FixedColor(hint.GetComponent<Image>(), HudPill);
        FixedColor(hint.text, HudText);
        // Câu dài (en) xuống dòng trong khung tối đa = bề ngang màn trừ lề, không tràn ra ngoài.
        hint.text.textWrappingMode = TextWrappingModes.Normal;
        hint.maxWidthMargin = 16;
        hint.Fit();
        hud.hintPill = hint.gameObject;
        hud.hintText = hint.text.GetComponent<LocalizedText>();
        hud.hintFit = hint;

        PillFit focus = AddLabelPill(content.transform, "Focus Name", K("clue_door"), ThemeToken.Warm, ThemeToken.OnWarm, 16,
            bold: true, padding: new Vector2(16, 7), radius: 12,
            anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 1), position: new Vector2(0, HudHintY));
        focus.gameObject.SetActive(false);
        hud.focusPill = focus.gameObject;
        hud.focusText = focus.text.GetComponent<LocalizedText>();
        hud.focusFit = focus;

        // Số manh mối của địa điểm: ghim địa điểm + "2/4" (trái, ngay dưới viên mục tiêu thu nhỏ — viên đó
        // dùng kính lúp cho tổng của cả vụ, nên ở đây dùng ghim để hai số không bị nhầm).
        Image counter = AddFixedRounded(content.transform, "Clue Counter", HudPill, 12);
        SetRect(counter.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -HudCounterTop), new Vector2(76, 32));
        GameObject glass = BuildPixelIconFixed(counter.transform, "Magnifier", LocationPinPixels, 1.75f, HudText);
        var glassRect = (RectTransform)glass.transform;
        glassRect.anchorMin = glassRect.anchorMax = new Vector2(0, 0.5f);
        glassRect.anchoredPosition = new Vector2(10 + 7, 0);
        TextMeshProUGUI count = AddDigitText(counter.transform, "Count", "0/0", 15);
        FixedColor(count, HudText);
        count.alignment = TextAlignmentOptions.MidlineLeft;
        count.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(count.rectTransform);
        count.rectTransform.offsetMin = new Vector2(10 + 14 + 6, 0);
        count.rectTransform.offsetMax = new Vector2(-10, 0);
        var countFit = counter.gameObject.AddComponent<PillFit>();
        countFit.text = count;
        countFit.padding = new Vector2(20, 0); // (30 trái + 10 phải) / 2
        countFit.fitHeight = false;
        countFit.Fit();
        hud.counter = counter.gameObject;
        hud.counterText = count;
        hud.counterFit = countFit;

        // Nút sổ tay: góc phải dưới, trên Prototype Slider.
        Button book = AddFlatButton(content.transform, "Notebook Button", ThemeToken.Card, 14, hud.OpenNotebook);
        var bookRect = (RectTransform)book.transform;
        SetRect(bookRect, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, HudBottom),
            new Vector2(HudButtonSize, HudButtonSize));
        Image bookIcon = AddImage(bookRect, "Icon", CaseIconGenerator.NotebookIcon, ThemeToken.Ink);
        Centered(bookIcon.rectTransform, Vector2.zero, new Vector2(30, 30));
        hud.notebookButton = bookRect;

        // Thanh "正在使用": icon + tên vật phẩm + 取消 (đáy, chừa chỗ cho nút sổ).
        Image held = AddRoundedImage(content.transform, "Held Bar", ThemeToken.Card, 16);
        held.raycastTarget = true;
        SetRect(held.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(20, HudBottom), Vector2.zero);
        held.rectTransform.offsetMin = new Vector2(20, HudBottom);
        held.rectTransform.offsetMax = new Vector2(-(20 + HudButtonSize + 10), HudBottom + HudButtonSize);
        Image heldFrame = AddRoundedImage(held.transform, "Icon Frame", ThemeToken.Pale, 10);
        SetRect(heldFrame.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(38, 38));
        (Image heldIcon, GameObject heldFallback) = AddClueIcon(heldFrame.transform, 30);
        hud.heldIcon = heldIcon;
        hud.heldIconFallback = heldFallback;

        var heldText = (RectTransform)CreateRect("Text", held.transform).transform;
        Stretch(heldText);
        heldText.offsetMin = new Vector2(8 + 38 + 8, 0);
        heldText.offsetMax = new Vector2(-(8 + 64 + 6), 0);
        TextMeshProUGUI caption = AddText(heldText, "Caption", K("nb_holding"), 11, FontStyles.Normal);
        Themed(caption, ThemeToken.Sub);
        caption.alignment = TextAlignmentOptions.TopLeft;
        caption.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(caption.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -7), new Vector2(0, 14));
        TextMeshProUGUI heldName = UseBoldFont(AddText(heldText, "Name", K("clue_door"), 15, FontStyles.Normal));
        Themed(heldName, ThemeToken.Ink);
        heldName.alignment = TextAlignmentOptions.BottomLeft;
        heldName.textWrappingMode = TextWrappingModes.NoWrap;
        heldName.overflowMode = TextOverflowModes.Ellipsis;
        SetRect(heldName.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 7), new Vector2(0, 22));
        EnableAutoSize(heldName, 11, 15);
        hud.heldName = heldName.GetComponent<LocalizedText>();

        Button cancel = CreateRaisedButton(held.transform, "Cancel Button", 36, SheetOutlineStyle, hud.CancelHeld, out RectTransform cancelContent);
        SetRect((RectTransform)cancel.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
            new Vector2(-8, 0), new Vector2(64, 36));
        TextMeshProUGUI cancelLabel = UseBoldFont(AddText(cancelContent, "Label", K("nb_cancel"), 14, FontStyles.Normal));
        Themed(cancelLabel, ThemeToken.Ink);
        Inset(cancelLabel.rectTransform, 4);
        EnableAutoSize(cancelLabel, 10, 14);
        held.gameObject.SetActive(false);
        hud.heldBar = held.gameObject;

        content.SetActive(false);
    }

    // ---------- Thẻ manh mối ----------

    private static ClueCardOverlay BuildClueCardOverlay(Transform root, CaseUIController controller)
    {
        GameObject holder = CreateRect("Case Clue Card", root);
        Stretch((RectTransform)holder.transform);
        var canvas = holder.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 40;
        holder.AddComponent<GraphicRaycaster>();
        var card = holder.AddComponent<ClueCardOverlay>();
        card.controller = controller;

        GameObject overlay = CreateRect("Overlay", holder.transform);
        Stretch((RectTransform)overlay.transform);
        Image scrim = NbImage(overlay.transform, "Scrim", NotebookTone.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();

        // Thẻ ghi chú giấy, băng dính trên đầu.
        Image paper = NbRounded(safe.transform, "Card", NotebookTone.Photo, 8, raycast: true);
        Centered(paper.rectTransform, new Vector2(0, 10), new Vector2(310, 0));
        AddColumnLayout(paper.gameObject, new RectOffset(22, 22, 26, 20), 10);
        paper.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        AddTape(paper.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(96, 24), -4f);

        TextMeshProUGUI header = NbColumnText(paper.transform, "Header", K("nb_clue_found"), 15, NotebookTone.Stamp, hand: true);
        header.alignment = TextAlignmentOptions.Top;

        // Ảnh polaroid với icon to.
        RectTransform photoRow = AddFixedRow(paper.transform, "Photo Row", 132);
        Image frame = NbRounded(photoRow, "Frame", NotebookTone.Paper, 4);
        Centered(frame.rectTransform, Vector2.zero, new Vector2(124, 124));
        Image pin = NbImage(frame.transform, "Pin", NotebookTone.Pin, _circle);
        SetRect(pin.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(12, 12));
        (Image icon, GameObject fallback) = AddClueIcon(frame.transform, 96);

        TextMeshProUGUI name = NbColumnText(paper.transform, "Name", K("clue_door"), 22, NotebookTone.Ink, hand: true);
        name.alignment = TextAlignmentOptions.Top;

        RectTransform badges = AddFixedRow(paper.transform, "Badges", 24);
        PillFit key = NbStamp(badges, "Key Badge", K("nb_key_evidence"), NotebookTone.Stamp, 12, out _, out _);
        SetRect((RectTransform)key.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        key.Fit();
        PillFit item = NbStamp(badges, "Item Badge", K("nb_item"), NotebookTone.Sub, 12, out _, out _);
        SetRect((RectTransform)item.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        item.Fit();
        item.gameObject.SetActive(false);

        TextMeshProUGUI desc = NbColumnText(paper.transform, "Description", K("clue_door_desc"), 14, NotebookTone.Ink);
        desc.lineSpacing = 6;
        TextMeshProUGUI proves = NbColumnText(paper.transform, "Proves", Lit("證明：…"), 13, NotebookTone.Stamp, hand: true);
        TextMeshProUGUI message = NbColumnText(paper.transform, "Message", Lit(""), 14, NotebookTone.Highlight, hand: true);
        message.gameObject.SetActive(false);

        AddSpacer(paper.transform, 4);
        AddMenuButton(paper.transform, "Store Button", 52, PrimaryStyle, card.Store, K("nb_store"), 17, ThemeToken.BtnFg);

        // Bản thu nhỏ bay vào nút sổ.
        Image ghost = NbRounded(overlay.transform, "Ghost", NotebookTone.Photo, 6);
        Centered(ghost.rectTransform, Vector2.zero, new Vector2(96, 110));
        AddTape(ghost.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(48, 14), -4f);
        Image ghostIcon = AddFixedImage(ghost.transform, "Icon", null, Color.white);
        ghostIcon.preserveAspect = true;
        Centered(ghostIcon.rectTransform, new Vector2(0, 4), new Vector2(72, 72));
        ghost.gameObject.SetActive(false);

        // Thông báo ngắn (ngoài Overlay để hiện cả khi không có thẻ; không chặn chạm).
        var toastGo = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup));
        toastGo.transform.SetParent(holder.transform, false);
        var toastRect = (RectTransform)toastGo.transform;
        SetRect(toastRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -230), Vector2.zero);
        var toastGroup = toastGo.GetComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;
        PillFit toast = AddLabelPill(toastRect, "Pill", K("nb_cant_combine"), ThemeToken.Ink, ThemeToken.Card, 15, bold: true,
            padding: new Vector2(18, 9), radius: 14, anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 0.5f), position: Vector2.zero);
        Object.DestroyImmediate(toast.text.GetComponent<LocalizedText>()); // chữ do code đặt
        toastGo.SetActive(false);

        card.overlay = overlay;
        card.card = paper.rectTransform;
        card.header = header.GetComponent<LocalizedText>();
        card.icon = icon;
        card.iconFallback = fallback;
        card.nameText = name.GetComponent<LocalizedText>();
        card.descText = desc.GetComponent<LocalizedText>();
        card.provesText = proves;
        card.keyBadge = key.gameObject;
        card.itemBadge = item.gameObject;
        card.messageText = message;
        card.ghost = ghost.rectTransform;
        card.ghostIcon = ghostIcon;
        card.toast = toastGroup;
        card.toastText = toast.text;
        card.toastFit = toast;
        overlay.SetActive(false);
        return card;
    }

    // ---------- 偵探筆記本 ----------

    private static CaseNotebook BuildCaseNotebook(Transform root, AnamorphARUIFlow flow, CampusSpots spots,
        CampusMapScreen campusMap, RenameDialog renameDialog)
    {
        GameObject holder = CreateRect("Case Notebook", root);
        Stretch((RectTransform)holder.transform);
        var nb = holder.AddComponent<CaseNotebook>();
        nb.flow = flow;
        nb.spots = spots;
        nb.campusMap = campusMap;
        nb.renameDialog = renameDialog;
        nb.navHeight = NavHeight;

        GameObject rootGo = CreateRect("Notebook", holder.transform);
        Stretch((RectTransform)rootGo.transform);
        nb.root = rootGo;

        // Nền phía sau sổ: chặn chạm xuống màn dưới (chế độ tab cũng cần, vì màn Collection cũ nằm dưới).
        Image back = NbImage(rootGo.transform, "Backdrop", NotebookTone.Scrim, raycast: true);
        Stretch(back.rectTransform);
        nb.scrim = back.gameObject;
        Image tabBg = AddImage(rootGo.transform, "Screen Bg", null, ThemeToken.Bg, raycast: true);
        Stretch(tabBg.rectTransform);
        tabBg.transform.SetAsFirstSibling();
        nb.tabBackground = tabBg.gameObject;

        GameObject safe = CreateRect("SafeArea", rootGo.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();

        // Sổ: bìa da + 3 tab giấy + trang giấy kẻ dòng.
        var book = (RectTransform)CreateRect("Book", safe.transform).transform;
        Stretch(book);
        book.offsetMin = new Vector2(12, NavHeight + nb.bottomMargin);
        book.offsetMax = new Vector2(-12, -14);
        nb.book = book;

        Image cover = NbRounded(book, "Cover", NotebookTone.Cover, 18);
        Stretch(cover.rectTransform);
        cover.rectTransform.offsetMax = new Vector2(0, -34);

        // Tab giấy (trên đầu trang).
        var tabRow = (RectTransform)CreateRect("Tabs", book).transform;
        SetRect(tabRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(-36, 42));
        var tabLayout = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        tabLayout.spacing = 6;
        tabLayout.childControlWidth = tabLayout.childControlHeight = true;
        tabLayout.childForceExpandWidth = tabLayout.childForceExpandHeight = true;
        (string key, UnityAction action)[] tabs =
        {
            ("nb_tab_evidence", nb.ShowEvidence), ("nb_tab_suspects", nb.ShowSuspects), ("nb_tab_locations", nb.ShowLocations),
        };
        foreach ((string key, UnityAction action) in tabs)
        {
            Image face = NbRounded(tabRow, "Tab " + key.Replace("nb_tab_", ""), NotebookTone.Tab, 10, raycast: true);
            var button = face.gameObject.AddComponent<Button>();
            SetupButtonColors(button, face);
            UnityEventTools.AddPersistentListener(button.onClick, action);
            TextMeshProUGUI label = NbText(face.transform, "Label", K(key), 17, NotebookTone.Ink, hand: true);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(4, 8);
            label.rectTransform.offsetMax = new Vector2(-4, -2);
            EnableAutoSize(label, 11, 17);
            nb.tabFaces.Add(face.GetComponent<NotebookColor>());
            nb.tabLabels.Add(label);
        }

        Image page = NbRounded(book, "Page", NotebookTone.Paper, 12, raycast: true);
        Stretch(page.rectTransform);
        page.rectTransform.offsetMin = new Vector2(8, 8);
        page.rectTransform.offsetMax = new Vector2(-8, -36);
        Transform pageT = page.transform;

        Image lines = NbImage(pageT, "Lines", NotebookTone.PaperLine, CaseIconGenerator.LinedPaper);
        lines.type = Image.Type.Tiled;
        lines.pixelsPerUnitMultiplier = 1f;
        Stretch(lines.rectTransform);
        lines.rectTransform.offsetMin = new Vector2(0, 8);
        lines.rectTransform.offsetMax = new Vector2(0, -56);
        Image margin = NbImage(pageT, "Margin", NotebookTone.Margin);
        SetRect(margin.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(2, 0));

        // Tiêu đề viết tay + số đã thu + nút đóng.
        TextMeshProUGUI title = NbText(pageT, "Title", K("nb_title"), 24, NotebookTone.Ink, hand: true);
        // Tiêu đề chiếm hết bề ngang trừ nút X; tự giảm tối đa 20% (24 → 19) rồi mới xuống dòng. Dòng đếm nằm ngay dưới.
        title.alignment = TextAlignmentOptions.BottomLeft;
        title.textWrappingMode = TextWrappingModes.Normal;
        SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(40, -4), new Vector2(-40 - 54, 30));
        EnableAutoSize(title, 19, 24);

        TextMeshProUGUI count = NbText(pageT, "Count", Lit("0/0"), 12, NotebookTone.Sub, hand: true);
        count.alignment = TextAlignmentOptions.TopLeft;
        count.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(count.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(40, -34), new Vector2(-40 - 54, 16));
        EnableAutoSize(count, 9, 12);
        nb.evidenceCount = count;

        Image close = NbRounded(pageT, "Close Button", NotebookTone.Tab, 10, raycast: true);
        SetRect(close.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(40, 40));
        var closeButton = close.gameObject.AddComponent<Button>();
        SetupButtonColors(closeButton, close);
        UnityEventTools.AddPersistentListener(closeButton.onClick, nb.Close);
        NbPixelIcon(close.transform, "X", ClosePixels, 2.5f, NotebookTone.Ink);
        nb.closeButton = close.gameObject;

        var pages = (RectTransform)CreateRect("Pages", pageT).transform;
        Stretch(pages);
        pages.offsetMin = new Vector2(36, 8);
        pages.offsetMax = new Vector2(-8, -52);

        nb.pages.Add(BuildEvidencePage(pages, nb));
        nb.pages.Add(BuildSuspectsPage(pages, nb));
        nb.pages.Add(BuildLocationsPage(pages, nb));

        // Bóng kéo thả (trên cùng, không chặn chạm để ô đích nhận được Drop).
        Image ghost = NbRounded(rootGo.transform, "Drag Ghost", NotebookTone.Photo, 6);
        Centered(ghost.rectTransform, Vector2.zero, new Vector2(64, 64));
        Image ghostIcon = AddFixedImage(ghost.transform, "Icon", null, Color.white);
        ghostIcon.preserveAspect = true;
        Inset(ghostIcon.rectTransform, 8);
        ghost.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        ghost.gameObject.SetActive(false);
        nb.dragGhost = ghost.rectTransform;
        nb.dragGhostIcon = ghostIcon;

        rootGo.SetActive(false);
        return nb;
    }

    private static GameObject BuildEvidencePage(Transform pages, CaseNotebook nb)
    {
        GameObject page = CreateRect("Evidence Page", pages);
        Stretch((RectTransform)page.transform);

        // Bộ lọc theo địa điểm (cuộn ngang).
        ScrollRect filters = AddScroll(page.transform, "Filters", horizontal: true, out RectTransform filterContent);
        SetRect((RectTransform)filters.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 32));
        var filterLayout = filterContent.gameObject.AddComponent<HorizontalLayoutGroup>();
        filterLayout.spacing = 6;
        filterLayout.padding = new RectOffset(0, 8, 2, 2);
        filterLayout.childControlWidth = false; // PillFit đặt bề rộng theo chữ
        filterLayout.childControlHeight = true;
        filterLayout.childForceExpandWidth = false;
        filterLayout.childForceExpandHeight = true;

        Image filter = NbRounded(filterContent, "Filter Template", NotebookTone.Tab, 12, raycast: true);
        var filterButton = filter.gameObject.AddComponent<Button>();
        SetupButtonColors(filterButton, filter);
        TextMeshProUGUI filterLabel = NbText(filter.transform, "Label", K("nb_filter_all"), 13, NotebookTone.Ink, hand: true);
        filterLabel.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(filterLabel.rectTransform);
        Object.DestroyImmediate(filterLabel.GetComponent<LocalizedText>());
        var filterFit = filter.gameObject.AddComponent<PillFit>();
        filterFit.text = filterLabel;
        filterFit.padding = new Vector2(12, 4);
        filterFit.fitHeight = false;
        var filterSize = filter.gameObject.AddComponent<LayoutElement>();
        filterSize.minWidth = 48;
        nb.filterParent = filterContent;

        // Mép phải mờ dần: báo còn bộ lọc bên phải (ẩn khi đã cuộn hết / vừa khung).
        CaseD4SpriteGenerator.Generate(); // sprite chưa có thì tạo (không ghi đè)
        Image fade = NbImage(filters.transform, "Fade Right", NotebookTone.Paper, CaseD4SpriteGenerator.Load(CaseD4SpriteGenerator.FadeRightPath));
        SetRect(fade.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(28, 0));
        fade.raycastTarget = false;
        fade.gameObject.AddComponent<ScrollEdgeFade>().scroll = filters;
        nb.filterTemplate = filterButton;

        // Lưới manh mối 3 cột.
        ScrollRect grid = AddScroll(page.transform, "Grid", horizontal: false, out RectTransform gridContent);
        Stretch((RectTransform)grid.transform);
        ((RectTransform)grid.transform).offsetMax = new Vector2(0, -40);
        var gridLayout = gridContent.gameObject.AddComponent<GridLayoutGroup>();
        gridLayout.cellSize = new Vector2(92, 118);
        gridLayout.spacing = new Vector2(8, 12);
        gridLayout.padding = new RectOffset(2, 2, 8, 70); // đáy chừa chỗ cho dải "chọn món thứ hai"
        gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gridLayout.constraintCount = 3;
        gridLayout.childAlignment = TextAnchor.UpperCenter;
        nb.gridParent = gridContent;
        nb.cellTemplate = BuildClueCell(gridContent, nb);

        // Dải chọn món thứ hai (合成 / 使用 trong sổ).
        Image banner = NbRounded(page.transform, "Pick Banner", NotebookTone.Highlight, 12, raycast: true);
        SetRect(banner.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(0, 54));
        TextMeshProUGUI pickText = NbText(banner.transform, "Text", Lit(""), 13, NotebookTone.Ink, hand: true);
        pickText.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(pickText.rectTransform);
        pickText.rectTransform.offsetMin = new Vector2(12, 4);
        pickText.rectTransform.offsetMax = new Vector2(-82, -4);
        EnableAutoSize(pickText, 10, 13);
        Button cancel = NbButton(banner.transform, "Cancel Button", K("nb_cancel"), 38, nb.CancelPick, NotebookTone.Photo, NotebookTone.Ink, 14);
        SetRect((RectTransform)cancel.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(66, 38));
        banner.gameObject.SetActive(false);
        nb.pickBanner = banner.gameObject;
        nb.pickText = pickText;

        BuildClueDetail(page.transform, nb);
        return page;
    }

    private static NotebookClueCell BuildClueCell(Transform grid, CaseNotebook nb)
    {
        var go = new GameObject("Cell Template", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(Button), typeof(NotebookClueCell));
        go.transform.SetParent(grid, false);
        var hit = go.GetComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);
        var button = go.GetComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        var cell = go.GetComponent<NotebookClueCell>();
        cell.notebook = nb;
        cell.button = button;
        UnityEventTools.AddPersistentListener(button.onClick, cell.OnTapped);

        // Viền chọn (món A đang chờ ghép).
        Image selected = NbRounded(go.transform, "Selected", NotebookTone.Highlight, 8);
        Stretch(selected.rectTransform);
        selected.rectTransform.offsetMin = new Vector2(-3, -3);
        selected.rectTransform.offsetMax = new Vector2(3, 3);
        selected.gameObject.SetActive(false);
        cell.selectedMark = selected.gameObject;

        // Ảnh polaroid ghim.
        Image photo = NbRounded(go.transform, "Photo", NotebookTone.Photo, 4);
        Stretch(photo.rectTransform);
        Image pic = NbRounded(photo.transform, "Picture", NotebookTone.Paper, 2);
        SetRect(pic.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(-12, 70));
        (Image icon, GameObject fallback) = AddClueIcon(pic.transform, 52);
        Image pin = NbImage(photo.transform, "Pin", NotebookTone.Pin, _circle);
        SetRect(pin.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -3), new Vector2(10, 10));
        Image keyMark = NbImage(photo.transform, "Key Mark", NotebookTone.Stamp, _circle);
        SetRect(keyMark.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-4, -4), new Vector2(9, 9));
        TextMeshProUGUI name = NbText(photo.transform, "Name", Lit(""), 12, NotebookTone.Ink, hand: true);
        name.textWrappingMode = TextWrappingModes.Normal;
        name.overflowMode = TextOverflowModes.Ellipsis;
        name.lineSpacing = -10;
        SetRect(name.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(-8, 34));
        EnableAutoSize(name, 9, 12);

        // Chưa có: ô nét đứt "?".
        Image unknown = AddImage(go.transform, "Unknown", _roundedDashed, ThemeToken.Sub);
        Object.DestroyImmediate(unknown.GetComponent<ThemeColor>());
        unknown.gameObject.AddComponent<NotebookColor>().tone = NotebookTone.Sub;
        unknown.type = Image.Type.Tiled;
        unknown.pixelsPerUnitMultiplier = 1f;
        Stretch(unknown.rectTransform);
        TextMeshProUGUI q = NbText(unknown.transform, "?", Lbl("?"), 24, NotebookTone.Sub);
        Stretch(q.rectTransform);
        unknown.gameObject.SetActive(false);

        cell.photo = photo.gameObject;
        cell.unknown = unknown.gameObject;
        cell.icon = icon;
        cell.iconFallback = fallback;
        cell.nameText = name;
        cell.keyMark = keyMark.gameObject;
        return cell;
    }

    private static void BuildClueDetail(Transform page, CaseNotebook nb)
    {
        Image detail = NbImage(page, "Detail", NotebookTone.Paper, raycast: true);
        Stretch(detail.rectTransform);
        detail.rectTransform.offsetMin = new Vector2(-6, 0);

        ScrollRect scroll = AddScroll(detail.transform, "Scroll", horizontal: false, out RectTransform column);
        Stretch((RectTransform)scroll.transform);
        ((RectTransform)scroll.transform).offsetMax = new Vector2(0, -44);
        AddColumnLayout(column.gameObject, new RectOffset(6, 6, 6, 16), 10);

        Button back = NbButton(detail.transform, "Back Button", K("nb_back"), 36, nb.CloseDetail, NotebookTone.Tab, NotebookTone.Ink, 14);
        SetRect((RectTransform)back.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -2), new Vector2(84, 36));

        RectTransform photoRow = AddFixedRow(column, "Photo Row", 150);
        Image frame = NbRounded(photoRow, "Frame", NotebookTone.Photo, 4);
        Centered(frame.rectTransform, Vector2.zero, new Vector2(140, 140));
        frame.rectTransform.localRotation = Quaternion.Euler(0, 0, -2f);
        Image pic = NbRounded(frame.transform, "Picture", NotebookTone.Paper, 2);
        Inset(pic.rectTransform, 8);
        (Image icon, GameObject fallback) = AddClueIcon(pic.transform, 104);
        AddTape(frame.transform, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(70, 18), 5f);

        TextMeshProUGUI name = NbColumnText(column, "Name", Lit(""), 22, NotebookTone.Ink, hand: true);
        RectTransform badges = AddFixedRow(column, "Badges", 24);
        PillFit key = NbStamp(badges, "Key Badge", K("nb_key_evidence"), NotebookTone.Stamp, 12, out _, out _);
        SetRect((RectTransform)key.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
        key.Fit();
        PillFit item = NbStamp(badges, "Item Badge", K("nb_item"), NotebookTone.Sub, 12, out _, out _);
        SetRect((RectTransform)item.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
        item.Fit();
        TextMeshProUGUI foundAt = NbColumnText(column, "Found At", Lit(""), 12, NotebookTone.Sub, hand: true);
        TextMeshProUGUI desc = NbColumnText(column, "Description", Lit(""), 14, NotebookTone.Ink);
        desc.lineSpacing = 6;
        TextMeshProUGUI proves = NbColumnText(column, "Proves", Lit(""), 14, NotebookTone.Stamp, hand: true);

        GameObject buttons = CreateRect("Buttons", column);
        var buttonLayout = buttons.AddComponent<HorizontalLayoutGroup>();
        buttonLayout.spacing = 10;
        buttonLayout.childControlWidth = buttonLayout.childControlHeight = true;
        buttonLayout.childForceExpandWidth = true;
        buttonLayout.childForceExpandHeight = false;
        Button use = NbButton(buttons.transform, "Use Button", K("nb_use"), 46, nb.BeginUse, NotebookTone.Highlight, NotebookTone.Ink, 17);
        Button combine = NbButton(buttons.transform, "Combine Button", K("nb_combine"), 46, nb.BeginCombine, NotebookTone.Tab, NotebookTone.Ink, 17);

        nb.detail = detail.gameObject;
        nb.detailIcon = icon;
        nb.detailIconFallback = fallback;
        nb.detailName = name;
        nb.detailDesc = desc;
        nb.detailProves = proves;
        nb.detailFoundAt = foundAt;
        nb.detailKeyBadge = key.gameObject;
        nb.detailItemBadge = item.gameObject;
        nb.useButton = use.gameObject;
        nb.combineButton = combine.gameObject;
        detail.gameObject.SetActive(false);
    }

    private static GameObject BuildSuspectsPage(Transform pages, CaseNotebook nb)
    {
        ScrollRect scroll = AddScroll(pages, "Suspects Page", horizontal: false, out RectTransform column);
        Stretch((RectTransform)scroll.transform);
        AddColumnLayout(column.gameObject, new RectOffset(2, 4, 8, 16), 16);
        nb.suspectParent = column;
        nb.suspectTemplate = BuildSuspectCard(column, nb);
        scroll.gameObject.SetActive(false);
        return scroll.gameObject;
    }

    private static NotebookSuspectCard BuildSuspectCard(Transform column, CaseNotebook nb)
    {
        Image card = NbRounded(column, "Suspect Template", NotebookTone.Photo, 6);
        AddColumnLayout(card.gameObject, new RectOffset(14, 14, 16, 14), 6);
        var s = card.gameObject.AddComponent<NotebookSuspectCard>();
        s.notebook = nb;
        AddTape(card.transform, new Vector2(0, 1), new Vector2(26, -2), new Vector2(56, 16), 20f);

        // Hàng đầu: chân dung · tên / thân phận · con dấu trạng thái.
        RectTransform top = AddFixedRow(card.transform, "Top", 92);
        Image frame = NbRounded(top, "Portrait Frame", NotebookTone.Paper, 3);
        SetRect(frame.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(72, 88));
        Image portrait = AddFixedImage(frame.transform, "Portrait", null, Color.white);
        portrait.preserveAspect = true;
        Inset(portrait.rectTransform, 4);
        GameObject placeholder = BuildPixelIconColors(frame.transform, "Placeholder", PortraitPixels, 6.4f, PortraitColors);
        s.portrait = portrait;
        s.portraitPlaceholder = placeholder;

        TextMeshProUGUI name = NbText(top, "Name", Lit(""), 21, NotebookTone.Ink, hand: true);
        name.alignment = TextAlignmentOptions.TopLeft;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(84, -4), new Vector2(-84, 28));
        EnableAutoSize(name, 14, 21);
        TextMeshProUGUI role = NbText(top, "Role", Lit(""), 12, NotebookTone.Sub);
        role.alignment = TextAlignmentOptions.TopLeft;
        role.textWrappingMode = TextWrappingModes.Normal;
        SetRect(role.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(84, -34), new Vector2(-84, 30));
        EnableAutoSize(role, 9, 12);

        PillFit status = NbStamp(top, "Status", K("sus_status_investigating"), NotebookTone.Sub, 14,
            out NotebookColor statusBorder, out NotebookColor statusColor);
        SetRect((RectTransform)status.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(84, 2), Vector2.zero);
        status.transform.localRotation = Quaternion.Euler(0, 0, 4f);
        Object.DestroyImmediate(status.text.GetComponent<LocalizedText>());
        status.Fit();
        s.statusText = status.text;
        s.statusColor = statusColor;
        s.statusBorder = statusBorder;
        s.statusFit = status;

        NbColumnText(card.transform, "Alibi Caption", K("nb_alibi"), 12, NotebookTone.Sub, hand: true);
        s.alibiText = NbColumnText(card.transform, "Alibi", Lit(""), 14, NotebookTone.Ink);
        s.nameText = name;
        s.roleText = role;

        // 備註 (CaseSuspect.noteKey, tuỳ chọn) — ẩn khi trống.
        GameObject note = CreateRect("Note", card.transform);
        AddColumnLayout(note, new RectOffset(0, 0, 2, 0), 4);
        NbColumnText(note.transform, "Caption", K("nb_note"), 12, NotebookTone.Sub, hand: true);
        s.noteText = NbColumnText(note.transform, "Text", Lit(""), 14, NotebookTone.Ink);
        note.SetActive(false);
        s.noteRoot = note;

        GameObject motive = CreateRect("Motive", card.transform);
        AddColumnLayout(motive, new RectOffset(0, 0, 4, 0), 4);
        NbColumnText(motive.transform, "Caption", K("nb_motive"), 12, NotebookTone.Stamp, hand: true);
        s.motiveText = NbColumnText(motive.transform, "Text", Lit(""), 14, NotebookTone.Ink);
        motive.SetActive(false);
        s.motiveRoot = motive;

        NbColumnText(card.transform, "Related Caption", K("nb_related"), 12, NotebookTone.Sub, hand: true);
        GameObject chips = CreateRect("Chips", card.transform);
        var chipGrid = chips.AddComponent<GridLayoutGroup>();
        chipGrid.cellSize = new Vector2(132, 30);
        chipGrid.spacing = new Vector2(6, 6);
        chipGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        chipGrid.constraintCount = 2;
        s.chipParent = (RectTransform)chips.transform;

        Image chip = NbRounded(chips.transform, "Chip Template", NotebookTone.Tab, 10, raycast: true);
        var chipButton = chip.gameObject.AddComponent<Button>();
        SetupButtonColors(chipButton, chip);
        TextMeshProUGUI chipLabel = NbText(chip.transform, "Label", Lit(""), 13, NotebookTone.Ink, hand: true);
        chipLabel.textWrappingMode = TextWrappingModes.NoWrap;
        chipLabel.overflowMode = TextOverflowModes.Ellipsis;
        Inset(chipLabel.rectTransform, 6);
        EnableAutoSize(chipLabel, 9, 13);
        s.chipTemplate = chipButton;
        s.noneText = NbColumnText(card.transform, "None", K("nb_none"), 12, NotebookTone.Sub, hand: true);
        return s;
    }

    private static GameObject BuildLocationsPage(Transform pages, CaseNotebook nb)
    {
        ScrollRect scroll = AddScroll(pages, "Locations Page", horizontal: false, out RectTransform column);
        Stretch((RectTransform)scroll.transform);
        AddColumnLayout(column.gameObject, new RectOffset(2, 4, 8, 16), 12);

        GameObject rows = CreateRect("Rows", column);
        AddColumnLayout(rows, new RectOffset(0, 0, 0, 0), 10);
        nb.locationParent = (RectTransform)rows.transform;
        nb.locationTemplate = BuildLocationRow(rows.transform, nb);

        NbButton(column, "Reopen Email Button", K("caseReopenEmail"), 46, nb.ReopenEmail, NotebookTone.Tab, NotebookTone.Ink, 16);
        scroll.gameObject.SetActive(false);
        return scroll.gameObject;
    }

    private static NotebookLocationRow BuildLocationRow(Transform parent, CaseNotebook nb)
    {
        Image card = NbRounded(parent, "Location Template", NotebookTone.Photo, 6, raycast: true);
        AddColumnLayout(card.gameObject, new RectOffset(12, 12, 10, 10), 4);
        var button = card.gameObject.AddComponent<Button>();
        SetupButtonColors(button, card);
        var row = card.gameObject.AddComponent<NotebookLocationRow>();
        row.notebook = nb;
        UnityEventTools.AddPersistentListener(button.onClick, row.OnTapped);

        RectTransform top = AddFixedRow(card.transform, "Top", 30);
        Image lockIcon = NbImage(top, "Lock", NotebookTone.Sub, _iconLock);
        SetRect(lockIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(16, 16));
        Image checkIcon = NbImage(top, "Check", NotebookTone.Good, _iconCheck);
        SetRect(checkIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(16, 16));
        TextMeshProUGUI name = NbText(top, "Name", Lit(""), 17, NotebookTone.Ink, hand: true);
        name.alignment = TextAlignmentOptions.MidlineLeft;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
        Stretch(name.rectTransform);
        name.rectTransform.offsetMin = new Vector2(22, 0);
        name.rectTransform.offsetMax = new Vector2(-84, 0);
        EnableAutoSize(name, 12, 17);
        PillFit status = NbStamp(top, "Status", K("caseStateOpen"), NotebookTone.Highlight, 13,
            out NotebookColor statusBorder, out NotebookColor statusColor);
        SetRect((RectTransform)status.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, Vector2.zero);
        Object.DestroyImmediate(status.text.GetComponent<LocalizedText>());
        status.shrinkNeighbor = name.rectTransform;
        status.neighborGap = 8;
        status.Fit();

        TextMeshProUGUI hint = NbColumnText(card.transform, "Hint", Lit(""), 12, NotebookTone.Sub);

        RectTransform bottom = AddFixedRow(card.transform, "Bottom", 40);
        TextMeshProUGUI clues = NbText(bottom, "Clue Count", Lit(""), 13, NotebookTone.Ink, hand: true);
        clues.alignment = TextAlignmentOptions.MidlineLeft;
        clues.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(clues.rectTransform, new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);

        // Thẻ nhỏ câu đố góc nhìn đã giải (gộp từ Bộ sưu tập cũ).
        Image puzzle = NbRounded(bottom, "Puzzle Card", NotebookTone.Paper, 4, raycast: true);
        SetRect(puzzle.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(150, 38));
        var puzzleButton = puzzle.gameObject.AddComponent<Button>();
        SetupButtonColors(puzzleButton, puzzle);
        UnityEventTools.AddPersistentListener(puzzleButton.onClick, row.OnPuzzleTapped);
        Image art = AddFixedRounded(puzzle.transform, "Art", ArtBlue, 3);
        SetRect(art.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(30, 30));
        BuildPixelIconColors(art.transform, "Cross", CrossPixels, 2.6f, ArtCrossColors);
        TextMeshProUGUI puzzleName = NbText(puzzle.transform, "Name", Lit(""), 12, NotebookTone.Ink, hand: true);
        puzzleName.alignment = TextAlignmentOptions.MidlineLeft;
        puzzleName.textWrappingMode = TextWrappingModes.NoWrap;
        puzzleName.overflowMode = TextOverflowModes.Ellipsis;
        Stretch(puzzleName.rectTransform);
        puzzleName.rectTransform.offsetMin = new Vector2(40, 0);
        puzzleName.rectTransform.offsetMax = new Vector2(-6, 0);
        EnableAutoSize(puzzleName, 9, 12);
        TextMeshProUGUI puzzleCaption = NbText(puzzle.transform, "Caption", K("nb_puzzle"), 9, NotebookTone.Sub, hand: true);
        puzzleCaption.alignment = TextAlignmentOptions.TopLeft;
        SetRect(puzzleCaption.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(40, -1), new Vector2(-46, 12));
        puzzleName.rectTransform.offsetMin = new Vector2(40, -4);

        row.nameText = name;
        row.statusText = status.text;
        row.statusColor = statusColor;
        row.statusBorder = statusBorder;
        row.statusFit = status;
        row.hintText = hint;
        row.clueCountText = clues;
        row.lockIcon = lockIcon.gameObject;
        row.checkIcon = checkIcon.gameObject;
        row.puzzleCard = puzzle.gameObject;
        row.puzzleName = puzzleName;
        return row;
    }

    // ---------- Debug giả lập B (thẻ Case Debug ở Cài đặt) ----------

    private static void AddCaseDebugD2(RectTransform debugCard, CaseDebugPanel debug)
    {
        AddColumnText(debugCard, Lit("模擬 B（AR）Simulate B (AR)"), 12, ThemeToken.Sub);
        var actions = new List<(string label, UnityAction action)>
        {
            ("找下一個線索 Find next clue here", debug.SimulateFindNextClue),
            ("切換 AR 焦點 Cycle AR focus", debug.SimulateCycleFocus),
            ("使用手上物品 Use held item", debug.SimulateUseHeld),
        };
        foreach ((string label, UnityAction action) in actions)
            BuildDashedButton(debugCard, "Sim " + label, 40, action, Lit(label), out _);
    }
}
#endif
