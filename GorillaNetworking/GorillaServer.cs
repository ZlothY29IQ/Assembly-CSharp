using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.CloudScriptModels;
using UnityEngine;
using UnityEngine.Networking;

namespace GorillaNetworking;

public class GorillaServer : MonoBehaviour, ISerializationCallbackReceiver
{
	[Serializable]
	public class VimBonusGrantResponse
	{
		public bool granted { get; set; }

		public int amount { get; set; }

		public int? balance { get; set; }

		public string skipReason { get; set; }
	}

	public static class VimBonusSkipReason
	{
		public const string NotConfigured = "NotConfigured";

		public const string EventClosed = "EventClosed";

		public const string NotSubscribed = "NotSubscribed";

		public const string AlreadyClaimedToday = "AlreadyClaimedToday";

		public const string GrantInProgress = "GrantInProgress";
	}

	[Serializable]
	public class ReconcileBundleRewardsResponse
	{
		public bool success { get; set; }

		public string errorMessage { get; set; }

		public int? reconciledBundleCount { get; set; }

		public List<string> grantedBundles { get; set; }
	}

	[Serializable]
	public class ClaimItemResponse
	{
		public bool granted { get; set; }
	}

	public class ClaimItemsResult
	{
		public readonly List<string> Granted = new List<string>();

		public readonly List<string> Refused = new List<string>();

		public readonly Dictionary<string, string> Errors = new Dictionary<string, string>();
	}

	public static volatile GorillaServer Instance;

	public string FeatureFlagsTitleDataKey = "DeployFeatureFlags";

	public List<string> DefaultDeployFeatureFlagsEnabled = new List<string>();

	private TitleDataFeatureFlags featureFlags = new TitleDataFeatureFlags();

	private bool debug;

	private JsonSerializerSettings serializationSettings = new JsonSerializerSettings
	{
		NullValueHandling = NullValueHandling.Ignore,
		DefaultValueHandling = DefaultValueHandling.Ignore,
		MissingMemberHandling = MissingMemberHandling.Ignore,
		ObjectCreationHandling = ObjectCreationHandling.Replace,
		ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
		TypeNameHandling = TypeNameHandling.Auto
	};

	private (bool valid, bool value) cachedVStumpGrabbablesFix;

	private (bool valid, bool value) cachedSuppressZonesInVStump;

	public static readonly bool CrossplayOptIn;

	public bool FeatureFlagsReady => featureFlags.ready;

	private PlayFab.CloudScriptModels.EntityKey playerEntity => new PlayFab.CloudScriptModels.EntityKey
	{
		Id = PlayFabSettings.staticPlayer.EntityId,
		Type = PlayFabSettings.staticPlayer.EntityType
	};

	public void Start()
	{
		featureFlags.FetchFeatureFlags();
	}

	private void Awake()
	{
		if (Instance == null)
		{
			Instance = this;
		}
		else
		{
			UnityEngine.Object.Destroy(this);
		}
	}

	public void ReturnCurrentVersion(ReturnCurrentVersionRequest request, Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "ReturnCurrentVersion result");
		errorCallback = DebugWrapCb(errorCallback, "ReturnCurrentVersion error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "ReturnCurrentVersionV2",
			FunctionParameter = request
		}, successCallback, errorCallback);
	}

	public void TryDistributeCurrency(Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "TryDistributeCurrency result");
		errorCallback = DebugWrapCb(errorCallback, "TryDistributeCurrency error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "TryDistributeCurrencyV2",
			FunctionParameter = new { }
		}, successCallback, errorCallback);
	}

	public void CheckAndGrantVimBonusReward(Action<VimBonusGrantResponse> successCallback, Action<string> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "CheckAndGrantVimBonusReward result");
		errorCallback = DebugWrapCb(errorCallback, "CheckAndGrantVimBonusReward error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "TryDistributeCurrencyV2",
			FunctionParameter = new
			{
				GrantType = "VimBonus"
			}
		}, (ExecuteFunctionResult result) =>
		{
			VimBonusGrantResponse vimBonusGrantResponse = null;
			try
			{
				if (result.FunctionResult != null)
				{
					vimBonusGrantResponse = JsonConvert.DeserializeObject<VimBonusGrantResponse>(result.FunctionResult.ToString(), serializationSettings);
				}
			}
			catch (Exception ex)
			{
				errorCallback("Failed to parse VIM bonus response: " + ex.Message);
				return;
			}
			if (vimBonusGrantResponse == null)
			{
				errorCallback("Empty VIM bonus response (error: " + result.Error?.Message + ")");
			}
			else
			{
				successCallback(vimBonusGrantResponse);
			}
		}, (PlayFabError error) =>
		{
			errorCallback(error.GenerateErrorReport());
		});
	}

	public void ReconcileBundleRewards(Action<ReconcileBundleRewardsResponse> successCallback, Action<string> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "ReconcileBundleRewards result");
		errorCallback = DebugWrapCb(errorCallback, "ReconcileBundleRewards error");
		if (!MothershipClientContext.IsClientLoggedIn())
		{
			errorCallback("Not logged in to Mothership");
		}
		else
		{
			StartCoroutine(SendReconcileBundleRewards(successCallback, errorCallback));
		}
	}

	private IEnumerator SendReconcileBundleRewards(Action<ReconcileBundleRewardsResponse> successCallback, Action<string> errorCallback)
	{
		string s = JsonConvert.SerializeObject(new
		{
			mothershipId = MothershipClientContext.MothershipId,
			mothershipToken = MothershipClientContext.Token,
			mothershipEnvId = MothershipClientApiUnity.EnvironmentId,
			mothershipDeploymentId = MothershipClientApiUnity.DeploymentId
		});
		using UnityWebRequest www = new UnityWebRequest(BackendApiUrl.Build(PlayFabAuthenticatorSettings.IapApiBaseUrl, "/api/ReconcileBundleRewards"), "POST");
		www.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(s));
		www.downloadHandler = new DownloadHandlerBuffer();
		www.SetRequestHeader("Content-Type", "application/json");
		www.timeout = 15;
		yield return www.SendWebRequest();
		if (www.result != UnityWebRequest.Result.Success)
		{
			errorCallback($"{www.responseCode}: {www.downloadHandler.text}");
			yield break;
		}
		ReconcileBundleRewardsResponse reconcileBundleRewardsResponse = JsonConvert.DeserializeObject<ReconcileBundleRewardsResponse>(www.downloadHandler.text);
		if (reconcileBundleRewardsResponse == null)
		{
			errorCallback($"{www.responseCode}: {www.downloadHandler.text}");
		}
		else
		{
			successCallback(reconcileBundleRewardsResponse);
		}
	}

	public void ClaimItem(string playFabItemId, Action<ClaimItemResponse> successCallback, Action<string> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "ClaimItem result");
		errorCallback = DebugWrapCb(errorCallback, "ClaimItem error");
		if (!MothershipClientContext.IsClientLoggedIn())
		{
			errorCallback("Not logged in to Mothership");
		}
		else
		{
			StartCoroutine(SendClaimItem(playFabItemId, successCallback, errorCallback));
		}
	}

	public void ClaimItems(IReadOnlyList<string> playFabItemIds, Action<ClaimItemsResult> onComplete)
	{
		ClaimItemsResult result = new ClaimItemsResult();
		if (playFabItemIds == null || playFabItemIds.Count == 0)
		{
			onComplete?.Invoke(result);
			return;
		}
		if (!MothershipClientContext.IsClientLoggedIn())
		{
			foreach (string playFabItemId in playFabItemIds)
			{
				result.Errors[playFabItemId] = "Not logged in to Mothership";
			}
			onComplete?.Invoke(result);
			return;
		}
		int pending = playFabItemIds.Count;
		foreach (string itemId in playFabItemIds)
		{
			StartCoroutine(SendClaimItem(itemId, (ClaimItemResponse response) =>
			{
				(response.granted ? result.Granted : result.Refused).Add(itemId);
				Finish();
			}, (string error) =>
			{
				result.Errors[itemId] = error;
				Finish();
			}));
		}
		void Finish()
		{
			if (--pending == 0)
			{
				onComplete?.Invoke(result);
			}
		}
	}

	private IEnumerator SendClaimItem(string playFabItemId, Action<ClaimItemResponse> successCallback, Action<string> errorCallback)
	{
		string s = JsonConvert.SerializeObject(new
		{
			mothershipId = MothershipClientContext.MothershipId,
			mothershipToken = MothershipClientContext.Token,
			mothershipEnvId = MothershipClientApiUnity.EnvironmentId,
			mothershipDeploymentId = MothershipClientApiUnity.DeploymentId,
			playFabItemId = playFabItemId
		});
		using UnityWebRequest www = new UnityWebRequest(BackendApiUrl.Build(PlayFabAuthenticatorSettings.IapApiBaseUrl, "/api/ClaimItem"), "POST");
		www.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(s));
		www.downloadHandler = new DownloadHandlerBuffer();
		www.SetRequestHeader("Content-Type", "application/json");
		www.timeout = 15;
		yield return www.SendWebRequest();
		if (www.result != UnityWebRequest.Result.Success)
		{
			errorCallback($"{www.responseCode}: {www.downloadHandler.text}");
			yield break;
		}
		ClaimItemResponse claimItemResponse = JsonConvert.DeserializeObject<ClaimItemResponse>(www.downloadHandler.text);
		if (claimItemResponse == null)
		{
			errorCallback($"{www.responseCode}: {www.downloadHandler.text}");
		}
		else
		{
			successCallback(claimItemResponse);
		}
	}

	public void AddOrRemoveDLCOwnership(Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "AddOrRemoveDLCOwnership result");
		errorCallback = DebugWrapCb(errorCallback, "AddOrRemoveDLCOwnership error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "AddOrRemoveDLCOwnershipV2",
			FunctionParameter = new { }
		}, successCallback, errorCallback);
	}

	public void BroadcastMyRoom(BroadcastMyRoomRequest request, Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "BroadcastMyRoom result");
		errorCallback = DebugWrapCb(errorCallback, "BroadcastMyRoom error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "BroadcastMyRoomV2",
			FunctionParameter = request
		}, successCallback, errorCallback);
	}

	public void UpdateUserCosmetics()
	{
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "UpdatePersonalCosmeticsList",
			FunctionParameter = new { },
			GeneratePlayStreamEvent = false
		}, (ExecuteFunctionResult result) =>
		{
			if (CosmeticsController.instance != null)
			{
				CosmeticsController.instance.CheckCosmeticsSharedGroup();
			}
		}, (PlayFabError error) =>
		{
		});
	}

	public void GetAcceptedAgreements(GetAcceptedAgreementsRequest request, Action<Dictionary<string, string>> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "GetAcceptedAgreements result");
		errorCallback = DebugWrapCb(errorCallback, "GetAcceptedAgreements json error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "GetAcceptedAgreements",
			FunctionParameter = string.Join(",", request.AgreementKeys),
			GeneratePlayStreamEvent = false
		}, (ExecuteFunctionResult result) =>
		{
			try
			{
				string value = Convert.ToString(result.FunctionResult);
				successCallback(JsonConvert.DeserializeObject<Dictionary<string, string>>(value));
			}
			catch (Exception arg)
			{
				errorCallback(new PlayFabError
				{
					ErrorMessage = $"Invalid format for GetAcceptedAgreements ({arg})",
					Error = PlayFabErrorCode.JsonParseError
				});
			}
		}, errorCallback);
	}

	public void SubmitAcceptedAgreements(SubmitAcceptedAgreementsRequest request, Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "SubmitAcceptedAgreements result");
		errorCallback = DebugWrapCb(errorCallback, "SubmitAcceptedAgreements error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "SubmitAcceptedAgreements",
			FunctionParameter = request.Agreements,
			GeneratePlayStreamEvent = false
		}, successCallback, errorCallback);
	}

	public void UploadGorillanalytics(object uploadData)
	{
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "Gorillanalytics",
			FunctionParameter = uploadData,
			GeneratePlayStreamEvent = false
		}, (ExecuteFunctionResult result) =>
		{
		}, (PlayFabError error) =>
		{
		});
	}

	public void CheckForBadName(CheckForBadNameRequest request, Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		if (PlayFabCloudScriptAPI.IsEntityLoggedIn())
		{
			successCallback = DebugWrapCb(successCallback, "CheckForBadName result");
			errorCallback = DebugWrapCb(errorCallback, "CheckForBadName error");
			PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
			{
				Entity = playerEntity,
				FunctionName = "CheckForBadName",
				FunctionParameter = new
				{
					name = request.name,
					forRoom = request.forRoom.ToString(),
					forTroop = request.forTroop.ToString()
				},
				GeneratePlayStreamEvent = false
			}, successCallback, errorCallback);
		}
	}

	public void GetRandomName(Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "GetRandomName result");
		errorCallback = DebugWrapCb(errorCallback, "GetRandomName error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "GetRandomName",
			GeneratePlayStreamEvent = false
		}, successCallback, errorCallback);
	}

	public void ReturnQueueStats(ReturnQueueStatsRequest request, Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "ReturnQueueStats result");
		errorCallback = DebugWrapCb(errorCallback, "ReturnQueueStats error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "ReturnQueueStats",
			FunctionParameter = new
			{
				QueueName = request.queueName
			},
			GeneratePlayStreamEvent = false
		}, successCallback, errorCallback);
	}

	public void ReturnVstumpMapStats(ReturnVstumpMapStatsRequest request, Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
	{
		successCallback = DebugWrapCb(successCallback, "ReturnVstumpMapStats result");
		errorCallback = DebugWrapCb(errorCallback, "ReturnVstumpMapStats error");
		PlayFabCloudScriptAPI.ExecuteFunction(new ExecuteFunctionRequest
		{
			Entity = playerEntity,
			FunctionName = "ReturnVstumpMapStats",
			FunctionParameter = new
			{
				MapIds = request.mapIds
			},
			GeneratePlayStreamEvent = false
		}, successCallback, errorCallback);
	}

	private Action<T> DebugWrapCb<T>(Action<T> cb, string label)
	{
		return (T arg) =>
		{
			_ = debug;
			cb(arg);
		};
	}

	private ExecuteFunctionResult toFunctionResult(PlayFab.ClientModels.ExecuteCloudScriptResult csResult)
	{
		FunctionExecutionError error = null;
		if (csResult.Error != null)
		{
			error = new FunctionExecutionError
			{
				Error = csResult.Error.Error,
				Message = csResult.Error.Message,
				StackTrace = csResult.Error.StackTrace
			};
		}
		return new ExecuteFunctionResult
		{
			CustomData = csResult.CustomData,
			Error = error,
			ExecutionTimeMilliseconds = Convert.ToInt32(Math.Round(csResult.ExecutionTimeSeconds * 1000.0)),
			FunctionName = csResult.FunctionName,
			FunctionResult = csResult.FunctionResult,
			FunctionResultTooLarge = csResult.FunctionResultTooLarge
		};
	}

	public void OnBeforeSerialize()
	{
		FeatureFlagsTitleDataKey = featureFlags.TitleDataKey;
		DefaultDeployFeatureFlagsEnabled.Clear();
		foreach (KeyValuePair<string, bool> @default in featureFlags.defaults)
		{
			if (@default.Value)
			{
				DefaultDeployFeatureFlagsEnabled.Add(@default.Key);
			}
		}
	}

	public void OnAfterDeserialize()
	{
		featureFlags.TitleDataKey = FeatureFlagsTitleDataKey;
		foreach (string item in DefaultDeployFeatureFlagsEnabled)
		{
			featureFlags.defaults.AddOrUpdate(item, value: true);
		}
	}

	public bool CheckIsInKIDOptInCohort()
	{
		return featureFlags.IsEnabled("2025-04-KIDOptIn");
	}

	public bool CheckIsInKIDRequiredCohort()
	{
		return featureFlags.IsEnabled("2025-04-KIDRequired");
	}

	public bool CheckOptedInKID()
	{
		return KIDManager.HasOptedInToKID;
	}

	public bool CheckIsTZE_Enabled()
	{
		return featureFlags.IsEnabled("2025-10-TelemetryZoneEventSampling");
	}

	public bool CheckIsMothershipTelemetryEnabled()
	{
		return featureFlags.IsEnabled("2025-09-MothershipAnalyticsSampleRate");
	}

	public bool CheckIsVStumpGrabbablesFixEnabled()
	{
		if (cachedVStumpGrabbablesFix.valid)
		{
			return cachedVStumpGrabbablesFix.value;
		}
		bool flag = featureFlags.IsEnabled("2026-04-VStumpGrabbablesFix");
		if (featureFlags.ready)
		{
			cachedVStumpGrabbablesFix.value = flag;
			cachedVStumpGrabbablesFix.valid = true;
		}
		return flag;
	}

	public bool CheckIsSuppressZonesInVStumpEnabled()
	{
		if (cachedSuppressZonesInVStump.valid)
		{
			return cachedSuppressZonesInVStump.value;
		}
		bool flag = featureFlags.IsEnabled("2026-04-SuppressZonesInVStump");
		if (featureFlags.ready)
		{
			cachedSuppressZonesInVStump.value = flag;
			cachedSuppressZonesInVStump.valid = true;
		}
		return flag;
	}

	public bool CheckRoomControlsEnabled()
	{
		return featureFlags.IsEnabled("2026-05-RoomControlsEnabled");
	}

	public bool CheckRoomControlsEnabledForUser(string playFabId)
	{
		return featureFlags.IsEnabledForUser("2026-05-RoomControlsEnabled", playFabId);
	}

	public bool CheckRoomControlsEnabledForAnyone()
	{
		return featureFlags.IsEnabledForAnyone("2026-05-RoomControlsEnabled");
	}

	public bool CheckAlarmClocksEnabled()
	{
		return featureFlags.IsEnabled("2026-09-AlarmClocksEnabled");
	}

	public bool CheckMostPlayersFrontPageRowEnabled()
	{
		return featureFlags.IsEnabled("2026-09-MostPlayersFrontPageRow");
	}

	public bool CheckProtectedQueuesEnabled()
	{
		if (CrossplayOptIn)
		{
			return featureFlags.IsEnabled("2026-11-ProtectedQueues");
		}
		return false;
	}
}
