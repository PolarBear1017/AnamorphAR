using UnityEngine;

/// <summary>
/// Gắn trên root FirstLight_UI: nối lời gọi tĩnh của CaseUI tới thẻ manh mối, sổ tay, HUD,
/// bảng mật mã và màn 對質 (D3). Không giữ trạng thái vụ án (nằm ở CaseService.Current).
/// </summary>
public sealed class CaseUIController : MonoBehaviour
{
    public AnamorphARUIFlow flow;
    public ClueCardOverlay clueCard;
    public CaseNotebook notebook;
    [Tooltip("Mục 筆記本 trên thanh dưới — đích thẻ bay vào khi không ở màn Play.")]
    public RectTransform navNotebookTarget;
    [Tooltip("Thanh dưới (bật khi đang hiện).")]
    public GameObject navBar;

    [Header("D3")]
    public CaseLockOverlay lockOverlay;
    public CaseConfrontationScreen confrontation;

    private void OnEnable() => CaseUI.Register(this);

    private void OnDisable() => CaseUI.Unregister(this);

    public string CurrentLocationId
    {
        get
        {
            CaseScenario scenario = CaseService.Current?.Scenario;
            if (scenario == null || flow == null || flow.Current != UIScreen.Play)
                return null;
            return CaseRules.LocationOfSpot(scenario, flow.CurrentSpotId)?.id;
        }
    }

    public void ShowCard(string clueId, string messageKey, bool isResult)
    {
        if (clueCard != null)
            clueCard.Enqueue(clueId, messageKey, isResult);
    }

    public void Toast(string key, string[] args)
    {
        if (clueCard != null)
            clueCard.Toast(key, args);
    }

    public void OpenNotebook()
    {
        if (notebook != null)
            notebook.OpenModal();
    }

    public bool OpenLock(string lockId)
    {
        if (lockOverlay == null)
            return false;
        lockOverlay.Open(lockId);
        return true;
    }

    public bool StartConfrontation(string suspectId)
    {
        if (confrontation == null)
            return false;
        return confrontation.Open(suspectId);
    }

    /// <summary>Đích bay của thẻ: nút sổ trên HUD (màn Play), hoặc mục 筆記本 trên thanh dưới.</summary>
    public RectTransform FlyTarget()
    {
        RectTransform hudButton = CaseHud.NotebookButton;
        if (hudButton != null && hudButton.gameObject.activeInHierarchy)
            return hudButton;
        if (navNotebookTarget != null && navNotebookTarget.gameObject.activeInHierarchy)
            return navNotebookTarget;
        return null;
    }
}
