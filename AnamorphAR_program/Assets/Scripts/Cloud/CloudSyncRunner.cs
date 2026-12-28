using UnityEngine;

/// <summary>CloudSync 的執行元件：轉送遊戲事件、計時，以及 App 暫停／恢復。由 CloudSync 建立。</summary>
public sealed class CloudSyncRunner : MonoBehaviour
{
    /// <summary>離開 App 超過這個時間（秒）才重新讀取雲端，節省免費額度。</summary>
    private const double RefreshAfterAway = 300;

    public CloudSyncEngine Engine { get; private set; }

    private readonly CloudSync.GameProgress _progress = new CloudSync.GameProgress();
    private bool _warnNewer;
    private float _nextUserCheck;
    private bool _wasReachable = true;
    private bool _paused;
    private System.DateTime _pausedAt;

    public void Initialize(ICloudBackend backend)
    {
        Engine = new CloudSyncEngine(new CloudSync.PlayerPrefsStore(), backend, _progress);
        Engine.OnNewerVersion += () =>
        {
            _warnNewer = true;
            Debug.LogWarning("[Cloud] 雲端進度來自較新版本的 App，暫停同步。");
        };
    }

    private void OnEnable()
    {
        SpotProgress.OnChanged += OnSolvedChanged;
        ArtNames.OnPlayerEdited += OnArtNameEdited;
        ArtNames.OnChanged += OnArtNamesChanged;
    }

    private void OnDisable()
    {
        SpotProgress.OnChanged -= OnSolvedChanged;
        ArtNames.OnPlayerEdited -= OnArtNameEdited;
        ArtNames.OnChanged -= OnArtNamesChanged;
    }

    private void OnSolvedChanged() => Engine?.OnSolvedChanged();
    private void OnArtNameEdited(int id, string name) => Engine?.OnArtNameEdited(id, name);
    private void OnArtNamesChanged() => Engine?.OnArtNamesChanged();

    private void Update()
    {
        if (Engine == null)
            return;
        if (_progress.flow == null)
            _progress.flow = FindAnyObjectByType<AnamorphARUIFlow>();

        if (Time.unscaledTime >= _nextUserCheck)
        {
            _nextUserCheck = Time.unscaledTime + 1f;
            Engine.SetSignedInUser(AuthService.UserId);
        }

        bool reachable = Application.internetReachability != NetworkReachability.NotReachable;
        if (reachable && !_wasReachable)
            Engine.RetrySoon();
        _wasReachable = reachable;

        Engine.Tick(Time.realtimeSinceStartupAsDouble);

        // 進入遊戲後才顯示，登入前的畫面看不到短訊息。
        if (_warnNewer && _progress.flow != null && _progress.flow.Current > UIScreen.Login)
        {
            _warnNewer = false;
            CaseUI.Toast("syncNewerVersion");
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (Engine == null || paused == _paused)
            return;
        _paused = paused;
        if (paused)
        {
            _pausedAt = System.DateTime.UtcNow;
            SavePlayTime();
            return;
        }
        Engine.RetrySoon();
        if ((System.DateTime.UtcNow - _pausedAt).TotalSeconds >= RefreshAfterAway)
            Engine.Refresh();
    }

    private void OnApplicationQuit() => SavePlayTime();

    private void SavePlayTime()
    {
        // CasePlayTimer 可能比這裡晚收到暫停事件，先請它寫入。
        var timer = FindAnyObjectByType<CasePlayTimer>();
        if (timer != null)
            timer.Flush();
        Engine?.OnPause();
    }
}
