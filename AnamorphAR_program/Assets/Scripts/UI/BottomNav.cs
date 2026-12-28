using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Thanh điều hướng dưới dùng chung (UI_Handoff_A.md mục 3.11): Bản đồ · Sưu tập · Cài đặt.
/// Nằm ngoài các màn, tự hiện ở MapCity / MapCampus / Collection / Settings và tô sáng mục đang mở.
/// </summary>
public sealed class BottomNav : MonoBehaviour
{
    public enum TabId { Map, Collection, Settings }

    [Serializable]
    public sealed class Tab
    {
        public TabId id;
        public GameObject activePill;   // nền viên thuốc sau icon khi đang chọn
        public ThemeColor icon;         // để trống với avatar (giữ màu riêng)
        public ThemeColor label;
        public GameObject activeRing;   // viền vàng quanh avatar khi đang chọn
    }

    public AnamorphARUIFlow flow;
    public GameObject bar;
    public List<Tab> tabs = new List<Tab>();

    private void Awake()
    {
        // 設定分頁的頭像文字：與選取外圈（activeRing）同一個父物件。
        TMP_Text initialLabel = null;
        foreach (Tab tab in tabs)
        {
            Transform initial = tab.id == TabId.Settings && tab.activeRing != null
                ? tab.activeRing.transform.parent.Find("Avatar/Initial")
                : null;
            if (initial != null)
                initialLabel = initial.GetComponent<TMP_Text>();
        }
        AccountNameView.Attach(gameObject, null, initialLabel);
    }

    private void OnEnable()
    {
        if (flow == null)
            return;
        flow.OnScreenChanged += Refresh;
        Refresh(flow.Current);
    }

    private void OnDisable()
    {
        if (flow != null)
            flow.OnScreenChanged -= Refresh;
    }

    private void Refresh(UIScreen screen)
    {
        TabId? active = TabFor(screen);
        if (bar != null)
            bar.SetActive(active.HasValue);
        if (!active.HasValue)
            return;

        foreach (Tab tab in tabs)
        {
            bool on = tab.id == active.Value;
            if (tab.activePill != null) tab.activePill.SetActive(on);
            if (tab.activeRing != null) tab.activeRing.SetActive(on);
            SetToken(tab.icon, on ? ThemeToken.Ink : ThemeToken.Sub);
            SetToken(tab.label, on ? ThemeToken.Ink : ThemeToken.Sub);
        }
    }

    private static TabId? TabFor(UIScreen screen)
    {
        switch (screen)
        {
            case UIScreen.MapCity:
            case UIScreen.MapCampus:
                return TabId.Map;
            case UIScreen.Collection:
                return TabId.Collection;
            case UIScreen.Settings:
                return TabId.Settings;
            default:
                return null;
        }
    }

    private static void SetToken(ThemeColor themeColor, ThemeToken token)
    {
        if (themeColor == null)
            return;
        themeColor.token = token;
        themeColor.Apply();
    }
}
