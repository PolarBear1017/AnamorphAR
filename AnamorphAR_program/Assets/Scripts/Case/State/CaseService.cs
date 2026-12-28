using System;
using UnityEngine;

/// <summary>
/// 介面從這裡取得目前使用的案件狀態。
/// MockCaseState（在 FirstLight_UI 根物件上）會在沒有人註冊時自動註冊；B/C 的正式版呼叫 Register(...)
/// 來取代它（任何時候呼叫都可以，UI 會監聽 OnChanged 並自動重繪）。
/// </summary>
public static class CaseService
{
    private static ICaseState _current;

    /// <summary>目前使用的狀態（null = 還沒有案件 → 地圖照舊運作）。</summary>
    public static ICaseState Current => _current;

    /// <summary>狀態改變，或換成另一個狀態物件時觸發。</summary>
    public static event Action OnChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _current = null;
        OnChanged = null;
    }

    /// <summary>將 <paramref name="state"/> 設為主要狀態（若已有舊的則取代）。</summary>
    public static void Register(ICaseState state)
    {
        if (ReferenceEquals(_current, state))
            return;
        if (_current != null)
            _current.OnChanged -= Raise;
        _current = state;
        if (_current != null)
            _current.OnChanged += Raise;
        Raise();
    }

    /// <summary>沒有人註冊時才註冊（模擬版用這個，避免蓋掉正式版）。</summary>
    public static void RegisterDefault(ICaseState state)
    {
        if (_current == null)
            Register(state);
    }

    public static void Unregister(ICaseState state)
    {
        if (ReferenceEquals(_current, state))
            Register(null);
    }

    private static void Raise() => OnChanged?.Invoke();
}
