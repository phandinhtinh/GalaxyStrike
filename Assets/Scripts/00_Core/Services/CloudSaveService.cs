// Galaxy Strike - Lưu save lên cloud bằng Google Play Games Saved Games (plugin GPGS 2.x).
//
// Chạy khi: Android + đã đăng nhập Play Games (LeaderboardService lo đăng nhập)
//           + đã bật Saved Games trong Play Console (Play Games Services > Configuration).
// Thiếu điều kiện nào thì service không làm gì, game vẫn chỉ lưu trên máy như cũ.
//
// Luồng:
//  1. Vừa đăng nhập: mở file cloud, đọc, so với save trên máy (CloudSaveMerge.Choose).
//     Cloud tiến độ cao hơn -> dùng bản cloud. Ngược lại -> đẩy bản trên máy lên.
//  2. Chỉ SAU bước 1 mới được upload, để một máy mới cài (save trống) không ghi đè
//     tiến độ trên cloud trước khi kịp đọc về.
//  3. Save thay đổi -> đánh dấu dirty, upload tối đa 1 lần / uploadIntervalSeconds,
//     và upload ngay khi app bị đưa xuống nền.

using System;
using System.Text;
using UnityEngine;
using GalaxyStrike.Leaderboard;
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;

namespace GalaxyStrike.Save
{
    [DefaultExecutionOrder(-120)]
    public sealed class CloudSaveService : SingletonBehaviour<CloudSaveService>
    {
        private const string FileName = "galaxystrike_save";

        [Tooltip("Khoảng cách tối thiểu (giây) giữa hai lần upload tự động")]
        [SerializeField, Min(10f)] private float uploadIntervalSeconds = 60f;

        /// <summary>Phát khi save trên máy vừa được thay bằng bản cloud.</summary>
        public event Action OnCloudSaveRestored;

        private bool initialSyncDone;
        private bool isSyncing;
        private bool isUploading;
        private bool dirty;
        private float lastUploadTime = float.NegativeInfinity;
        private SaveData pendingCloudSave;
        private bool subscribedToSave;
        private bool subscribedToSignIn;

        /// <summary>Đã đọc cloud xong và đang tự đồng bộ.</summary>
        public bool IsSynced => initialSyncDone;

        private static bool CanUseCloud =>
            Application.platform == RuntimePlatform.Android &&
            LeaderboardService.Instance != null &&
            LeaderboardService.Instance.IsSignedIn &&
            PlayGamesPlatform.Instance != null &&
            PlayGamesPlatform.Instance.SavedGame != null;

        private void Start()
        {
            LeaderboardService leaderboard = LeaderboardService.Instance;
            if (leaderboard != null)
            {
                leaderboard.OnSignInChanged += HandleSignInChanged;
                subscribedToSignIn = true;
                if (leaderboard.IsSignedIn)
                    BeginInitialSync();
            }

            SaveManager save = SaveManager.Instance;
            if (save != null)
            {
                save.OnDataChanged += HandleSaveChanged;
                subscribedToSave = true;
            }
        }

        protected override void OnSingletonDestroyed()
        {
            if (subscribedToSignIn && LeaderboardService.Instance != null)
                LeaderboardService.Instance.OnSignInChanged -= HandleSignInChanged;
            if (subscribedToSave && SaveManager.Instance != null)
                SaveManager.Instance.OnDataChanged -= HandleSaveChanged;
        }

        private void HandleSignInChanged(bool signedIn)
        {
            if (signedIn)
                BeginInitialSync();
            else
                initialSyncDone = false;
        }

        private void HandleSaveChanged()
        {
            if (initialSyncDone)
                dirty = true;
        }

        private void Update()
        {
            // Bản cloud về lúc đang trong trận: chờ ra khỏi GameScene mới áp, tránh thay dữ liệu giữa màn.
            if (pendingCloudSave != null && !IsInGameplay())
            {
                SaveData cloud = pendingCloudSave;
                pendingCloudSave = null;
                ApplyCloud(cloud);
            }

            if (dirty && initialSyncDone && !isUploading &&
                Time.unscaledTime - lastUploadTime >= uploadIntervalSeconds)
            {
                Upload();
            }
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused && dirty && initialSyncDone && !isUploading)
                Upload();
        }

        private static bool IsInGameplay() => GameManager.Instance != null;

        // =====================================================================
        // ĐỌC LẦN ĐẦU
        // =====================================================================

        /// <summary>Đọc save trên cloud và chọn bản giữ lại. Gọi lại được (vd. khi đăng nhập lại).</summary>
        public void BeginInitialSync()
        {
            if (isSyncing || initialSyncDone || !CanUseCloud)
                return;

            isSyncing = true;
            OpenFile((status, metadata) =>
            {
                if (status != SavedGameRequestStatus.Success || metadata == null)
                {
                    FinishSyncWithError($"mở file thất bại ({status})");
                    return;
                }

                PlayGamesPlatform.Instance.SavedGame.ReadBinaryData(metadata, (readStatus, bytes) =>
                {
                    if (readStatus != SavedGameRequestStatus.Success)
                    {
                        FinishSyncWithError($"đọc file thất bại ({readStatus})");
                        return;
                    }

                    HandleCloudBytes(bytes);
                });
            });
        }

        private void FinishSyncWithError(string reason)
        {
            isSyncing = false;
            // Không đánh dấu đã đồng bộ: không upload để khỏi ghi đè cloud khi chưa đọc được.
            Debug.LogWarning("[CloudSave] Chưa đồng bộ được: " + reason);
        }

        private void HandleCloudBytes(byte[] bytes)
        {
            isSyncing = false;
            SaveManager save = SaveManager.Instance;
            if (save == null)
                return;

            SaveData cloud = null;
            if (bytes != null && bytes.Length > 0)
            {
                string blob = Encoding.UTF8.GetString(bytes);
                if (!SaveManager.TryDecodeCloudBlob(blob, out cloud))
                {
                    Debug.LogWarning("[CloudSave] Bản cloud không hợp lệ, sẽ ghi đè bằng bản trên máy.");
                    cloud = null;
                }
            }

            if (CloudSaveMerge.Choose(save.Data, cloud) == CloudSaveChoice.UseCloud)
            {
                if (IsInGameplay())
                    pendingCloudSave = cloud;
                else
                    ApplyCloud(cloud);
                return;
            }

            initialSyncDone = true;
            Debug.Log("[CloudSave] Giữ save trên máy, đẩy lên cloud.");
            Upload();
        }

        private void ApplyCloud(SaveData cloud)
        {
            SaveManager save = SaveManager.Instance;
            if (save == null || !save.TryApplyCloudSave(cloud))
                return;

            initialSyncDone = true;

            // Bản trên máy giờ đã giống cloud, chỉ cần upload nếu gộp thêm giao dịch IAP từ máy.
            dirty = true;
            lastUploadTime = Time.unscaledTime;

            Debug.Log("[CloudSave] Đã khôi phục tiến độ từ cloud.");
            GalaxyStrike.UI.Toast.Show("Progress restored from Google Play.", GalaxyStrike.UI.ToastKind.Success);
            OnCloudSaveRestored?.Invoke();
        }

        // =====================================================================
        // UPLOAD
        // =====================================================================

        /// <summary>Đẩy save hiện tại lên cloud ngay (bỏ qua giới hạn tần suất).</summary>
        public void Upload()
        {
            if (!initialSyncDone || isUploading || !CanUseCloud || SaveManager.Instance == null)
                return;

            SaveManager save = SaveManager.Instance;
            byte[] bytes = Encoding.UTF8.GetBytes(save.ExportCloudBlob());
            string description = $"Stage {save.Data.highestLevel} - Lv {save.Data.accountLevel}";

            isUploading = true;
            dirty = false;
            lastUploadTime = Time.unscaledTime;

            // Mỗi lần ghi phải mở lại file để lấy metadata mới nhất.
            OpenFile((status, metadata) =>
            {
                if (status != SavedGameRequestStatus.Success || metadata == null)
                {
                    FinishUpload(false, $"mở file thất bại ({status})");
                    return;
                }

                SavedGameMetadataUpdate update = new SavedGameMetadataUpdate.Builder()
                    .WithUpdatedDescription(description)
                    .Build();

                PlayGamesPlatform.Instance.SavedGame.CommitUpdate(metadata, update, bytes,
                    (commitStatus, _) => FinishUpload(
                        commitStatus == SavedGameRequestStatus.Success,
                        $"ghi file thất bại ({commitStatus})"));
            });
        }

        private void FinishUpload(bool success, string failureReason)
        {
            isUploading = false;
            if (success)
                return;

            dirty = true;   // thử lại ở lượt sau
            Debug.LogWarning("[CloudSave] Upload chưa thành công: " + failureReason);
        }

        private static void OpenFile(Action<SavedGameRequestStatus, ISavedGameMetadata> onOpened)
        {
            PlayGamesPlatform.Instance.SavedGame.OpenWithAutomaticConflictResolution(
                FileName,
                DataSource.ReadCacheOrNetwork,
                ConflictResolutionStrategy.UseMostRecentlySaved,
                onOpened);
        }
    }
}
