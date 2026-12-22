using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using ServiceEntry = Unity.Services.Leaderboards.Models.LeaderboardEntry;
using Unity.Services.Analytics;
using UnityEngine.UnityConsent;

/// <summary>
/// Custom class of methods which need internet to work. If these methods fail,
/// then it disables online functionality attempts.
/// </summary>
public class OnlineServices : MonoBehaviour
{
    /// <summary>
    /// Whether we have access to online services such as unity analytics or leaderboard.
    /// </summary>
    public static bool online;

    private static Task<bool> initializationTask;

    /// <summary>The latest score upload. Finished once nothing is being sent.</summary>
    private static Task uploadTask = Task.CompletedTask;

    /// <summary>PlayerPrefs key listing the leaderboards with a score still to send.</summary>
    private const string PendingListKey = "PendingScores";
    private const string PendingScoreSuffix = "PendingScore";
    private const int MaxAttempts = 3;

    async private void Awake() {
        initializationTask = GoOnlineAfterSceneLoad();
        online = await initializationTask;
        if (online) Settings.instance.playerLeaderboardName = await OnlineServices.GetPlayerName();
    }

    /// <summary>
    /// Waits a frame before connecting. In the editor, the Leaderboards package
    /// clears its service just after the first scene loads (after Awake), so
    /// initializing any earlier gets undone.
    /// </summary>
    private static async Task<bool> GoOnlineAfterSceneLoad()
    {
        await Task.Yield();
        return await TryToGoOnline();
    }

    /// <summary>
    /// Waits for Unity Services initialization to finish. Safe to call before Awake completes.
    /// </summary>
    public static Task<bool> WaitForInitializationAsync()
    {
        return initializationTask ?? Task.FromResult(online);
    }

    private static bool IsConnectivityFailure(System.Exception e)
    {
        if (e is LeaderboardsException le && le.Reason == LeaderboardsExceptionReason.NoInternetConnection)
            return true;
        string message = e.Message;
        return message.Contains("Network Error")
            || message.Contains("Unable to connect")
            || message.Contains("401")
            || message.Contains("403")
            || message.Contains("Not authorized");
    }

    private static void HandleServiceFailure(System.Exception e, string context)
    {
        if (IsConnectivityFailure(e))
        {
            Debug.LogWarning(context + ": " + e.Message + " Going offline.");
            online = false;
        }
        else
        {
            Debug.LogWarning(context + ": " + e.Message);
        }
    }

    /// <summary>
    /// Tries to connect to Unity Services and sign in the player anonymously.
    /// Sets online to true if successful, false otherwise.
    /// </summary>
    /// <returns>True if it succeeded, false otherwise.</returns>
    public static async Task<bool> TryToGoOnline()
    {
        try
        {
            await UnityServices.InitializeAsync();
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            online = true;
            StartUpload();
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Failed to go online: " + e);
            // Some errors (like signing in twice) still leave us connected
            online = UnityServices.State == ServicesInitializationState.Initialized
                     && AuthenticationService.Instance.IsSignedIn;
            if (online)
            {
                StartUpload();
                if (LevelSelect.instance != null) LevelSelect.instance.ReloadAllLevels();
            }
            return online;
        }
    }

    /// <summary>
    /// Saves a score to be sent to the leaderboard, and sends it now if online.
    /// Unsent scores stay saved and are retried later, even after a restart.
    /// </summary>
    /// <param name="leaderboardID">ID of the leaderboard.</param>
    /// <param name="score">Score (time) to add to the leaderboard.</param>
    public static void SubmitScore(string leaderboardID, float score)
    {
        // Only the fastest unsent time per level matters
        string key = leaderboardID + PendingScoreSuffix;
        PlayerPrefs.SetFloat(key, Mathf.Min(score, PlayerPrefs.GetFloat(key, float.PositiveInfinity)));

        List<string> pending = GetPendingIDs();
        if (!pending.Contains(leaderboardID)) pending.Add(leaderboardID);
        SavePendingIDs(pending);

        if (online) StartUpload();
    }

    private static List<string> GetPendingIDs()
    {
        return new List<string>(PlayerPrefs.GetString(PendingListKey, "")
            .Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
    }

    private static void SavePendingIDs(List<string> ids)
    {
        PlayerPrefs.SetString(PendingListKey, string.Join(",", ids));
        PlayerPrefs.Save();
    }

    /// <summary>Sends unsent scores once any upload already running has finished.</summary>
    private static void StartUpload()
    {
        uploadTask = UploadPendingScores(uploadTask);
    }

    private static async Task UploadPendingScores(Task previousUpload)
    {
        await previousUpload;
        foreach (string leaderboardID in GetPendingIDs())
        {
            if (!online) return;
            string key = leaderboardID + PendingScoreSuffix;
            float score = PlayerPrefs.GetFloat(key, float.PositiveInfinity);
            try
            {
                await WithRetries(() => LeaderboardsService.Instance.AddPlayerScoreAsync(leaderboardID, score));

                // Keep it queued if a faster time was set while this one was sending
                if (PlayerPrefs.GetFloat(key, float.PositiveInfinity) < score) continue;
                List<string> pending = GetPendingIDs();
                pending.Remove(leaderboardID);
                SavePendingIDs(pending);
                PlayerPrefs.DeleteKey(key);
            }
            catch (System.Exception e)
            {
                HandleServiceFailure(e, "Failed to add player score to leaderboard " + leaderboardID);
            }
        }
    }

    /// <summary>Runs a request, trying again with a short wait if it fails.</summary>
    private static async Task<T> WithRetries<T>(System.Func<Task<T>> request)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await request();
            }
            catch (System.Exception e) when (attempt < MaxAttempts && !IsMissingEntry(e))
            {
                Debug.LogWarning("Request failed (attempt " + attempt + "): " + e.Message);
                await Task.Delay(500 * attempt);
            }
        }
    }

    private static bool IsMissingEntry(System.Exception e)
    {
        return e is LeaderboardsException le && le.Reason == LeaderboardsExceptionReason.EntryNotFound;
    }

    /// <summary>
    /// Records an event with Unity Analytics. If it fails, it sets online to false.
    /// </summary>
    /// <param name="e">Event to record.</param>
    public static void RecordEvent(Unity.Services.Analytics.Event e)
    {
        try
        {
            AnalyticsService.Instance.RecordEvent(e);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("Failed to record Unity Event: " + ex.Message + " Going offline.");
            online = false;
        }
    }

    /// <summary>
    /// Gets some amount of scores from the leaderboard.
    /// Sets online to false if it fails to connect.
    /// </summary>
    /// <param name="leaderboardID">The ID (from Unity website)of the leaderboard to get.</param>
    /// <param name="options">GetScoresOptions to modify what scores to get from the leaderboard.</param>
    /// <returns>The leaderboard results, or null if it failed.</returns>
    public async static Task<List<ServiceEntry>> GetScores(string leaderboardID, GetScoresOptions options = null)
    {
        try
        {
            await uploadTask; // So a time that was just set is included
            var response = await WithRetries(() => LeaderboardsService.Instance.GetScoresAsync(leaderboardID, options));
            return response.Results;
        }
        catch (System.Exception e)
        {
            HandleServiceFailure(e, "Failed to retrieve scores");
            return null;
        }
    }

    /// <summary>
    /// Gets some amount of scores from the leaderboard around the player.
    /// Sets online to false if it fails to connect.
    /// </summary>
    /// <param name="leaderboardID">The ID (from Unity website)of the leaderboard to get.</param>
    /// <param name="options">GetPlayerRangeOptions to modify what scores to get from the leaderboard.</param>
    /// <returns>The results (empty if the player has no time), or null if it failed.</returns>
    public async static Task<List<ServiceEntry>> GetPlayerRangeAsync(string leaderboardID, GetPlayerRangeOptions options = null)
    {
        try
        {
            await uploadTask;
            var response = await WithRetries(() => LeaderboardsService.Instance.GetPlayerRangeAsync(leaderboardID, options));
            return response.Results;
        }
        catch (System.Exception e)
        {
            if (IsMissingEntry(e)) return new List<ServiceEntry>();
            HandleServiceFailure(e, "Failed to retrieve scores around player on " + leaderboardID);
            return null;
        }
    }

    /// <summary>
    /// Gets the player's name from the Authentication services. Sets online to
    /// to false if it fails.
    /// </summary>
    /// <returns></returns>
    public async static Task<string> GetPlayerName()
    {
        try
        {
            return await AuthenticationService.Instance.GetPlayerNameAsync();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("Failed to get player name: " + ex.Message + " Going offline.");
            online = false;
            return null;
        }
    }

    /// <summary>
    /// Updates the player's name in the authentication service or sets online
    /// to false if it fails.
    /// </summary>
    /// <param name="name">What to update the player's name to.</param>
    /// <returns>The saved name including its #suffix, or null if it failed.</returns>
    public async static Task<string> UpdatePlayerName(string name)
    {
        try
        {
            return await AuthenticationService.Instance.UpdatePlayerNameAsync(name);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("Failed to update player name: " + ex.Message + " Going offline.");
            online = false;
            return null;
        }
    }

    /// <summary>
    /// Starts or stops collecting data using analytics service or sets
    /// online to false if it fails.
    /// </summary>
    /// <param name="collect">Whether to collect data or not.</param>
    public static void ChangeDataCollection(bool collect)
    {
        try
        {
            ConsentState cs = new ConsentState();
            if (collect)
            {
                // cs.AdsIntent = ConsentStatus.Denied;
                cs.AnalyticsIntent = ConsentStatus.Granted;
            }
            else
            {
                // cs.AdsIntent = ConsentStatus.Denied;
                cs.AnalyticsIntent = ConsentStatus.Denied;
            }
            EndUserConsent.SetConsentState(cs);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("Failed to change data collection: " + ex.Message + " Going offline.");
            online = false;
        }
    }
    
    /// <summary>
    /// Requests the analytics service to delete the collected data or sets
    /// online to false if it fails.
    /// </summary>
    public static void RequestDataDeletion()
    {
        try
        {
            AnalyticsService.Instance.RequestDataDeletion();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("Failed to request data deletion: " + ex.Message + " Going offline.");
            online = false;
        }
    }
}
