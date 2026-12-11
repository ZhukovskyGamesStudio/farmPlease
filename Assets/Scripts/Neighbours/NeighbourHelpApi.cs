using System;
using System.Collections.Generic;
using System.Text;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Neighbours {
    /// <summary>Client for /api/help: send help, read pending help, fuel status.</summary>
    public class NeighbourHelpApi : BaseApi {
        [Serializable]
        public class HelpAction {
            public string type;
            public int x, y;
        }

        [Serializable]
        private class PostHelpBody {
            public string targetId, helperId, helperNickname;
            public List<HelpAction> actions = new();
        }

        [Serializable]
        public class PendingHelp {
            public string id, helperId, helperNickname, type, createdAt;
            public int x, y;
        }

        [Serializable]
        private class PendingResponse {
            public List<PendingHelp> helps = new();
        }

        [Serializable]
        private class IdsBody {
            public List<string> ids = new();
        }

        [Serializable]
        public class Status {
            public int fuelLeft, fuelMax, actionsPerFarm, actionsOnTarget;
            public string refillAt;
        }

        [Serializable]
        public class Leader {
            public string playerId, nickname;
            public int helps;
        }

        [Serializable]
        private class LeadersResponse {
            public List<Leader> leaders = new();
        }

        public static async UniTask<List<Leader>> GetLeadersAsync() {
            (long code, string text) = await SendAsync("GET", $"{BaseUrl}/help/leaders", null);
            return code == 200 ? TryParse<LeadersResponse>(text)?.leaders : null;
        }

        [Serializable]
        private class ErrorResponse {
            public string error;
        }

        /// <summary>Returns null on success, otherwise the reason.</summary>
        public static async UniTask<string> PostHelpAsync(string targetId, string helperId, string nickname, HelpAction action) {
            var body = new PostHelpBody { targetId = targetId, helperId = helperId, helperNickname = nickname };
            body.actions.Add(action);
            (long code, string text) = await SendAsync("POST", $"{BaseUrl}/help", JsonUtility.ToJson(body));
            if (code == 201) {
                return null;
            }

            if (code == 429) {
                return "limit";
            }

            ErrorResponse error = TryParse<ErrorResponse>(text);
            return error?.error ?? $"network ({code})";
        }

        public static async UniTask<List<PendingHelp>> GetPendingAsync(string playerId) {
            (long code, string text) = await SendAsync("GET", $"{BaseUrl}/help/pending/{playerId}", null);
            return code == 200 ? TryParse<PendingResponse>(text)?.helps : null;
        }

        public static async UniTask MarkAppliedAsync(string playerId, List<string> ids) {
            var body = new IdsBody { ids = ids };
            await SendAsync("POST", $"{BaseUrl}/help/applied/{playerId}", JsonUtility.ToJson(body));
        }

        public static async UniTask<Status> GetStatusAsync(string playerId, string targetId) {
            (long code, string text) = await SendAsync("GET", $"{BaseUrl}/help/status/{playerId}?target={UnityWebRequest.EscapeURL(targetId)}", null);
            return code == 200 ? TryParse<Status>(text) : null;
        }

        private static async UniTask<(long, string)> SendAsync(string method, string url, string json) {
            using var req = new UnityWebRequest(url, method);
            if (json != null) {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.SetRequestHeader("Content-Type", "application/json");
            }

            req.downloadHandler = new DownloadHandlerBuffer();
            try {
                await req.SendWebRequest().ToUniTask();
            } catch (UnityWebRequestException e) {
                return (e.ResponseCode, e.Text);
            } catch (Exception e) {
                Debug.LogWarning($"Help API {method} {url} failed: {e.Message}");
                return (0, null);
            }

            return (req.responseCode, req.downloadHandler.text);
        }

        private static T TryParse<T>(string json) where T : class {
            if (string.IsNullOrEmpty(json)) {
                return null;
            }

            try {
                return JsonUtility.FromJson<T>(json);
            } catch {
                return null;
            }
        }
    }
}
