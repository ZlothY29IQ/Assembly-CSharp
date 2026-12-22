using System;
using System.Collections.Generic;
using System.Text;
using GorillaNetworking;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

namespace GorillaTagScripts.Builder;

public class SharedBlocksTerminal : MonoBehaviour
{
	public enum ScreenType
	{
		NO_DRIVER,
		SEARCH,
		LOADING,
		ERROR,
		SCAN_INFO,
		OTHER_DRIVER,
		BROWSE
	}

	public enum TerminalState
	{
		NoStatus,
		Searching,
		NotFound,
		Found,
		Loading,
		LoadSuccess,
		LoadFail
	}

	public class SharedBlocksTerminalState
	{
		public ScreenType currentScreen;

		public TerminalState state;

		public int driverID;
	}

	private enum BrowseLoadView
	{
		None,
		Loading,
		Result
	}

	public const string SHARE_BLOCKS_TERMINAL_PROMPT_KEY = "SHARE_BLOCKS_TERMINAL_PROMPT";

	public const string SHARE_BLOCKS_TERMINAL_CONTROL_BUTTON_KEY = "SHARE_BLOCKS_TERMINAL_CONTROL_BUTTON";

	public const string SHARE_BLOCKS_TERMINAL_CONTROL_BUTTON_AVAILABLE_KEY = "SHARE_BLOCKS_TERMINAL_CONTROL_BUTTON_AVAILABLE";

	public const string SHARE_BLOCKS_TERMINAL_CONTROL_BUTTON_LOCKED_KEY = "SHARE_BLOCKS_TERMINAL_CONTROL_BUTTON_LOCKED";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_SEARCH_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_SEARCH";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_MAP_FOUND_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_MAP_FOUND";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_MAP_NOT_FOUND_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_MAP_NOT_FOUND";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_LOADING_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_LOADING";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_LOAD_SUCCESS_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_LOAD_SUCCESS";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_LOAD_FAILED_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_LOAD_FAILED";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_NOT_CONTROLLER_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_NOT_CONTROLLER";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_NO_SELECTION_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_NO_SELECTION";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_IN_PROGRESS_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_IN_PROGRESS";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_WAIT_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_WAIT";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_LOBBY_LOAD_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_LOBBY_LOAD";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_LOBBY_UNLOAD_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_LOBBY_UNLOAD";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_ROOM_LOAD_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_ROOM_LOAD";

	public const string SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_ROOM_UNLOAD_KEY = "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_ROOM_UNLOAD";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_LOADED_LABEL_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_LOADED_LABEL";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_LOADED_NONE_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_LOADED_NONE";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_MAP_SEARCH_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_MAP_SEARCH";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_VOTES_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_VOTES";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_MAPS_LABEL_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_MAPS_LABEL";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_LOBBY_TEXT_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_LOBBY_TEXT";

	public const string SHARE_BLOCKS_TERMINAL_ERROR_TITLE_KEY = "SHARE_BLOCKS_TERMINAL_ERROR_TITLE";

	public const string SHARE_BLOCKS_TERMINAL_ERROR_INSTRUCTIONS_KEY = "SHARE_BLOCKS_TERMINAL_ERROR_INSTRUCTIONS";

	public const string SHARE_BLOCKS_TERMINAL_ERROR_BACK_KEY = "SHARE_BLOCKS_TERMINAL_ERROR_BACK";

	public const string SHARE_BLOCKS_TERMINAL_INFO_TITLE_KEY = "SHARE_BLOCKS_TERMINAL_INFO_TITLE";

	public const string SHARE_BLOCKS_TERMINAL_INFO_DATA_KEY = "SHARE_BLOCKS_TERMINAL_INFO_DATA";

	public const string SHARE_BLOCKS_TERMINAL_INFO_ENTER_KEY = "SHARE_BLOCKS_TERMINAL_INFO_ENTER";

	public const string SHARE_BLOCKS_TERMINAL_OTHER_DRIVER_KEY = "SHARE_BLOCKS_TERMINAL_OTHER_DRIVER";

	public const string SHARE_BLOCKS_TERMINAL_CONTROLLER_LABEL_KEY = "SHARE_BLOCKS_TERMINAL_CONTROLLER_LABEL";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_LOBBY_TEXT_FORMAT_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_LOBBY_TEXT_FORMAT";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_ERROR_INVALID_LENGTH_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_ERROR_INVALID_LENGTH";

	public const string SHARE_BLOCKS_TERMINAL_SEARCH_ERROR_INVALID_ID_KEY = "SHARE_BLOCKS_TERMINAL_SEARCH_ERROR_INVALID_ID";

	[SerializeField]
	private GTZone tableZone = GTZone.monkeBlocksShared;

	[SerializeField]
	private TMP_Text currentMapSelectionText;

	[SerializeField]
	private TMP_Text statusMessageText;

	[SerializeField]
	private TMP_Text currentDriverText;

	[SerializeField]
	private TMP_Text currentDriverLabel;

	[SerializeField]
	private LocalizedText _currentDriverLoc;

	[SerializeField]
	private SharedBlocksScreen noDriverScreen;

	[SerializeField]
	private SharedBlocksScreenSearch searchScreen;

	[SerializeField]
	private SharedBlocksScreenBrowse browseScreen;

	[SerializeField]
	private TMP_Text screenSwitchLabel;

	[SerializeField]
	private GorillaPressableButton terminalControlButton;

	[SerializeField]
	private float loadMapCooldown = 30f;

	[SerializeField]
	private float loadRandomMapCooldown = 3f;

	[SerializeField]
	private SharedBlocksScreen loadScreen;

	[SerializeField]
	private TMP_Text loadScreenText;

	[SerializeField]
	private float loadResultSeconds = 2.5f;

	[SerializeField]
	private float loadTimeoutSeconds = 30f;

	[SerializeField]
	private GorillaFriendCollider lobbyTrigger;

	private SharedBlocksManager.SharedBlocksMap selectedMap;

	private SharedBlocksScreen currentScreen;

	private BuilderTable linkedTable;

	public const int NO_DRIVER_ID = -2;

	private bool awaitingWebRequest;

	private string requestedMapID;

	public const string POINTER = "> ";

	public Action<bool> OnMapLoadComplete;

	private bool isTerminalLocked;

	private SharedBlocksTerminalState localState;

	private int cachedLocalPlayerID = -1;

	private bool isLoadingMap;

	private bool pendingRandomAfterMapsLoaded;

	private bool randomMapsRequestInProgress;

	private bool hasPendingSortRandom;

	private SharedBlocksBrowseSort pendingSortRandom;

	private bool showSearchScreen;

	private BrowseLoadView browseLoadView;

	private string browseLoadMapName;

	private float browseLoadViewEndTime;

	private float lastLoadTime;

	private float lastRandomLoadTime;

	private bool useNametags;

	private bool hasInitialized;

	private static StringBuilder sb = new StringBuilder();

	private VRRig driverRig;

	private static List<VRRig> tempRigs = new List<VRRig>(16);

	private int playersInRoom;

	public SharedBlocksManager.SharedBlocksMap SelectedMap => selectedMap;

	public bool IsTerminalLocked => isTerminalLocked;

	private int playersInLobby => lobbyTrigger.playerIDsCurrentlyTouching.Count;

	public bool IsDriver => localState.driverID == NetworkSystem.Instance.LocalPlayer.ActorNumber;

	public int GetDriverID => localState.driverID;

	public BuilderTable GetTable()
	{
		return linkedTable;
	}

	public static string MapIDToDisplayedString(string mapID)
	{
		if (mapID.IsNullOrEmpty())
		{
			return "____-____";
		}
		int num = 4;
		sb.Clear();
		if (mapID.Length > num)
		{
			sb.Append(mapID.Substring(0, num));
			sb.Append("-");
			sb.Append(mapID.Substring(num));
			int repeatCount = 9 - sb.Length;
			sb.Append('_', repeatCount);
		}
		else
		{
			sb.Append(mapID.Substring(0));
			int repeatCount2 = num - sb.Length;
			sb.Append('_', repeatCount2);
			sb.Append("-____");
		}
		return sb.ToString();
	}

	public static string GetLoadedMapText(string mapID, string mapDisplayName = null)
	{
		string defaultResult = "LOADED MAP : " + (SharedBlocksManager.IsMapIDValid(mapID) ? MapIDToDisplayedString(mapID) : "NONE");
		if (!LocalisationManager.TryGetKeyForCurrentLocale(SharedBlocksManager.IsMapIDValid(mapID) ? "SHARE_BLOCKS_TERMINAL_SEARCH_LOADED_LABEL" : "SHARE_BLOCKS_TERMINAL_SEARCH_LOADED_NONE", out var result, defaultResult))
		{
			Debug.LogWarning("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for SHARE MY BLOCKS SEARCH TERMINAL localization [SHARE_BLOCKS_TERMINAL_SEARCH_LOADED_LABEL]");
		}
		if (mapDisplayName.IsNullOrEmpty())
		{
			mapDisplayName = MapIDToDisplayedString(mapID);
		}
		return result.Replace("{mapDisplayName}", mapDisplayName);
	}

	public static string GetMapDisplayName(SharedBlocksManager.SharedBlocksMap map)
	{
		if (map == null)
		{
			return string.Empty;
		}
		if (!(GorillaComputer.instance != null) || !GorillaComputer.instance.NametagsEnabled || !KIDManager.HasPermissionToUseFeature(EKIDFeatures.Custom_Nametags) || map.CreatorNickName.IsNullOrEmpty())
		{
			return MapIDToDisplayedString(map.MapID);
		}
		if (map.SlotNumber <= 0)
		{
			return map.CreatorNickName;
		}
		return $"{map.CreatorNickName} #{map.SlotNumber}";
	}

	public void Init(BuilderTable table)
	{
		if (!hasInitialized)
		{
			localState = new SharedBlocksTerminalState
			{
				state = TerminalState.NoStatus,
				driverID = -2
			};
			GameEvents.OnSharedBlocksKeyboardButtonPressedEvent.AddListener(PressButton);
			terminalControlButton.onPressButton.AddListener(OnTerminalControlPressed);
			SetTerminalState(TerminalState.NoStatus);
			RefreshActiveScreen();
			linkedTable = table;
			table.linkedTerminal = this;
			linkedTable.OnMapLoaded.AddListener(OnSharedBlocksMapLoaded);
			linkedTable.OnMapLoadFailed.AddListener(OnSharedBlocksMapLoadFailed);
			linkedTable.OnMapCleared.AddListener(OnSharedBlocksMapLoadStart);
			NetworkSystem.Instance.OnMultiplayerStarted += new Action(OnJoinedRoom);
			NetworkSystem.Instance.OnReturnedToSinglePlayer += new Action(OnReturnedToSinglePlayer);
			hasInitialized = true;
		}
	}

	private void Start()
	{
		if (!hasInitialized && BuilderTable.TryGetBuilderTableForZone(tableZone, out var table))
		{
			Init(table);
		}
		else
		{
			Debug.LogWarning("Could not find builder table for zone " + tableZone);
		}
	}

	private void LateUpdate()
	{
		UpdateBrowseLoadView();
		if (localState.driverID != -2 && !(GorillaComputer.instance == null) && useNametags != GorillaComputer.instance.NametagsEnabled)
		{
			useNametags = GorillaComputer.instance.NametagsEnabled;
			RefreshDriverNickname();
		}
	}

	private void OnDestroy()
	{
		GameEvents.OnSharedBlocksKeyboardButtonPressedEvent.RemoveListener(PressButton);
		if (terminalControlButton != null)
		{
			terminalControlButton.onPressButton.RemoveListener(OnTerminalControlPressed);
		}
		if (NetworkSystem.Instance != null)
		{
			NetworkSystem.Instance.OnMultiplayerStarted -= new Action(OnJoinedRoom);
			NetworkSystem.Instance.OnReturnedToSinglePlayer -= new Action(OnReturnedToSinglePlayer);
		}
		if (SharedBlocksManager.instance != null)
		{
			SharedBlocksManager.instance.OnGetPopularMapsComplete -= OnRandomMapsLoadedForRandomButton;
			SharedBlocksManager.instance.OnBrowseMapsUpdated -= OnBrowseMapsLoadedForSortRandom;
		}
		pendingRandomAfterMapsLoaded = false;
		randomMapsRequestInProgress = false;
		hasPendingSortRandom = false;
		if (linkedTable != null)
		{
			linkedTable.OnMapLoaded.RemoveListener(OnSharedBlocksMapLoaded);
			linkedTable.OnMapLoadFailed.RemoveListener(OnSharedBlocksMapLoadFailed);
			linkedTable.OnMapCleared.RemoveListener(OnSharedBlocksMapLoadStart);
		}
	}

	private void RefreshActiveScreen()
	{
		if (localState.driverID == -2)
		{
			if (currentScreen != noDriverScreen)
			{
				if (currentScreen != null)
				{
					currentScreen.Hide();
				}
				currentScreen = noDriverScreen;
				currentScreen.Show();
			}
			statusMessageText.gameObject.SetActive(value: false);
		}
		else
		{
			SharedBlocksScreen sharedBlocksScreen = searchScreen;
			if (browseLoadView != BrowseLoadView.None)
			{
				sharedBlocksScreen = loadScreen;
			}
			else if (browseScreen != null && !showSearchScreen)
			{
				sharedBlocksScreen = browseScreen;
			}
			if (currentScreen != sharedBlocksScreen)
			{
				if (currentScreen != null)
				{
					currentScreen.Hide();
				}
				currentScreen = sharedBlocksScreen;
				currentScreen.Show();
			}
			if (sharedBlocksScreen != searchScreen)
			{
				statusMessageText.gameObject.SetActive(value: false);
			}
		}
		RefreshScreenSwitchLabel();
	}

	private bool CanUseBrowseLoadView()
	{
		if (browseScreen != null && loadScreen != null && loadScreenText != null && localState.driverID != -2)
		{
			return !showSearchScreen;
		}
		return false;
	}

	private void BeginBrowseLoadView(string mapName)
	{
		if (CanUseBrowseLoadView())
		{
			browseLoadView = BrowseLoadView.Loading;
			browseLoadViewEndTime = Time.time + loadTimeoutSeconds;
			browseLoadMapName = mapName;
			loadScreenText.text = "LOADING MAP\n" + mapName;
			RefreshActiveScreen();
		}
	}

	private void ShowBrowseLoadResult(bool success, string failMessage)
	{
		if (browseLoadView == BrowseLoadView.Loading)
		{
			browseLoadView = BrowseLoadView.Result;
			if (success)
			{
				loadScreenText.text = "LOAD SUCCESSFUL\n" + browseLoadMapName;
			}
			else
			{
				loadScreenText.text = (failMessage.IsNullOrEmpty() ? "LOAD FAILED" : ("LOAD FAILED\n" + failMessage));
			}
			browseLoadViewEndTime = Time.time + loadResultSeconds;
		}
	}

	private void UpdateBrowseLoadView()
	{
		if (browseLoadView != BrowseLoadView.None && !(Time.time < browseLoadViewEndTime))
		{
			if (browseLoadView == BrowseLoadView.Loading)
			{
				isLoadingMap = false;
				ShowBrowseLoadResult(success: false, null);
			}
			else
			{
				browseLoadView = BrowseLoadView.None;
				SetTerminalState(TerminalState.NoStatus);
				RefreshActiveScreen();
			}
		}
	}

	public static string GetMapNameForID(string mapID)
	{
		if (SharedBlocksManager.instance != null && SharedBlocksManager.instance.TryGetBrowseMapByID(mapID, out var map))
		{
			return GetMapDisplayName(map);
		}
		return MapIDToDisplayedString(mapID);
	}

	private void RefreshScreenSwitchLabel()
	{
		if (!(screenSwitchLabel == null))
		{
			bool flag = browseScreen != null && currentScreen == searchScreen;
			screenSwitchLabel.text = (flag ? "BROWSE" : "SEARCH");
		}
	}

	private void ResetBrowseState()
	{
		showSearchScreen = false;
		hasPendingSortRandom = false;
		browseLoadView = BrowseLoadView.None;
		if (SharedBlocksManager.instance != null)
		{
			SharedBlocksManager.instance.OnBrowseMapsUpdated -= OnBrowseMapsLoadedForSortRandom;
		}
		if (browseScreen != null)
		{
			browseScreen.ResetBrowse();
		}
	}

	private void SetTerminalState(TerminalState state)
	{
		localState.state = state;
		string result = "";
		string text = "";
		if (localState.driverID != -2)
		{
			switch (state)
			{
			case TerminalState.NoStatus:
				statusMessageText.gameObject.SetActive(value: false);
				break;
			case TerminalState.Searching:
				text = "SEARCHING...";
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_SEARCH", out result, text))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [SHARE_BLOCKS_TERMINAL_STATUS_SEARCH]");
				}
				SetStatusText(result);
				break;
			case TerminalState.Found:
				text = "MAP FOUND. PRESS 'ENTER' TO LOAD";
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_MAP_FOUND", out result, text))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [SHARE_BLOCKS_TERMINAL_STATUS_MAP_FOUND]");
				}
				SetStatusText(result);
				break;
			case TerminalState.NotFound:
				text = "MAP NOT FOUND";
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_MAP_NOT_FOUND", out result, text))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [SHARE_BLOCKS_TERMINAL_STATUS_MAP_NOT_FOUND]");
				}
				SetStatusText(result);
				break;
			case TerminalState.Loading:
				text = "LOADING...";
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_LOADING", out result, text))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [SHARE_BLOCKS_TERMINAL_STATUS_LOADING]");
				}
				SetStatusText(result);
				break;
			case TerminalState.LoadSuccess:
				text = "LOAD SUCCESS";
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_LOAD_SUCCESS", out result, text))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [SHARE_BLOCKS_TERMINAL_STATUS_LOAD_SUCCESS]");
				}
				SetStatusText(result);
				break;
			case TerminalState.LoadFail:
				text = "LOAD FAILED";
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_LOAD_FAILED", out result, text))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [SHARE_BLOCKS_TERMINAL_STATUS_LOAD_FAILED]");
				}
				SetStatusText(result);
				break;
			}
		}
		else
		{
			statusMessageText.gameObject.SetActive(value: false);
		}
	}

	public void SelectMapIDAndOpenInfo(string mapID)
	{
		if (!awaitingWebRequest)
		{
			selectedMap = null;
			awaitingWebRequest = true;
			requestedMapID = mapID;
			SetTerminalState(TerminalState.Searching);
			SharedBlocksManager.instance.RequestMapDataFromID(mapID, OnPlayerMapRequestComplete);
		}
	}

	private void OnPlayerMapRequestComplete(SharedBlocksManager.SharedBlocksMap response)
	{
		if (!awaitingWebRequest)
		{
			return;
		}
		awaitingWebRequest = false;
		requestedMapID = null;
		if (IsDriver)
		{
			if (response == null || response.MapID == null)
			{
				SetTerminalState(TerminalState.NotFound);
				return;
			}
			selectedMap = response;
			SetTerminalState(TerminalState.Found);
		}
	}

	private bool CanChangeMapState(bool load, out string disallowedReason)
	{
		disallowedReason = "";
		if (NetworkSystem.Instance.InRoom)
		{
			RefreshLobbyCount();
			if (!AreAllPlayersInLobby())
			{
				disallowedReason = "ALL PLAYERS IN THE ROOM MUST BE INSIDE THE LOBBY BEFORE " + (load ? "" : "UN") + "LOADING A MAP.";
				string text = (load ? "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_LOBBY_LOAD" : "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_LOBBY_UNLOAD");
				if (!LocalisationManager.TryGetKeyForCurrentLocale(text, out var result, disallowedReason))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [" + text + "]");
				}
				disallowedReason = result;
				return false;
			}
			return true;
		}
		disallowedReason = "MUST BE IN A ROOM BEFORE  " + (load ? "" : "UN") + "LOADING A MAP.";
		string text2 = (load ? "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_ROOM_LOAD" : "SHARE_BLOCKS_TERMINAL_STATUS_DISALLOWED_ROOM_UNLOAD");
		if (!LocalisationManager.TryGetKeyForCurrentLocale(text2, out var result2, disallowedReason))
		{
			Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [" + text2 + "]");
		}
		disallowedReason = result2;
		return false;
	}

	public void SetStatusText(string text)
	{
		if (browseLoadView == BrowseLoadView.None)
		{
			if (browseScreen != null && currentScreen == browseScreen && browseScreen.ShowStatus(text))
			{
				statusMessageText.gameObject.SetActive(value: false);
				return;
			}
			statusMessageText.text = text;
			statusMessageText.gameObject.SetActive(value: true);
		}
	}

	private bool IsLocalPlayerInLobby()
	{
		if (!isActiveAndEnabled)
		{
			return false;
		}
		if (!lobbyTrigger.playerIDsCurrentlyTouching.Contains(VRRig.LocalRig.creator.UserId))
		{
			return false;
		}
		return true;
	}

	public bool AreAllPlayersInLobby()
	{
		if (!isActiveAndEnabled)
		{
			return false;
		}
		return playersInLobby == playersInRoom;
	}

	public string GetLobbyText()
	{
		string defaultResult = "PLAYERS IN ROOM {0}\nPLAYERS IN LOBBY {1}";
		if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_SEARCH_LOBBY_TEXT_FORMAT", out var result, defaultResult))
		{
			Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for MONKE BLOCKS SCAN KIOSK localization [SHARE_BLOCKS_TERMINAL_SEARCH_LOBBY_TEXT_FORMAT]");
		}
		return string.Format(result, playersInRoom, playersInLobby);
	}

	public void RefreshLobbyCount()
	{
		if (NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom)
		{
			playersInRoom = NetworkSystem.Instance.RoomPlayerCount;
		}
		else
		{
			playersInRoom = 0;
		}
	}

	public void PressButton(SharedBlocksKeyboardBindings buttonPressed)
	{
		if (localState.driverID == -2)
		{
			return;
		}
		if (!IsDriver)
		{
			if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_NOT_CONTROLLER", out var result, "NOT TERMINAL CONTROLLER"))
			{
				Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for SHARE MY BLOCKS TERMINAL localization [SHARE_BLOCKS_TERMINAL_STATUS_NOT_CONTROLLER]");
			}
			SetStatusText(result);
		}
		else
		{
			if (localState.state == TerminalState.Searching || localState.state == TerminalState.Loading)
			{
				return;
			}
			switch (buttonPressed)
			{
			case SharedBlocksKeyboardBindings.up:
				OnUpButtonPressed();
				break;
			case SharedBlocksKeyboardBindings.down:
				OnDownButtonPressed();
				break;
			case SharedBlocksKeyboardBindings.delete:
				OnDeleteButtonPressed();
				break;
			case SharedBlocksKeyboardBindings.enter:
				OnSelectButtonPressed();
				break;
			case SharedBlocksKeyboardBindings.random:
				if (browseScreen != null && currentScreen == browseScreen)
				{
					LoadRandomMapFromSort(browseScreen.CurrentSort);
				}
				else
				{
					OnRandomizeButtonPressed();
				}
				break;
			case SharedBlocksKeyboardBindings.back:
				OnBackButtonPressed();
				break;
			case SharedBlocksKeyboardBindings.left:
				OnSortStepPressed(next: false);
				break;
			case SharedBlocksKeyboardBindings.right:
				OnSortStepPressed(next: true);
				break;
			case SharedBlocksKeyboardBindings.zero:
			case SharedBlocksKeyboardBindings.one:
			case SharedBlocksKeyboardBindings.two:
			case SharedBlocksKeyboardBindings.three:
			case SharedBlocksKeyboardBindings.four:
			case SharedBlocksKeyboardBindings.five:
			case SharedBlocksKeyboardBindings.six:
			case SharedBlocksKeyboardBindings.seven:
			case SharedBlocksKeyboardBindings.eight:
			case SharedBlocksKeyboardBindings.nine:
				OnNumberPressed((int)buttonPressed);
				break;
			default:
				if (buttonPressed >= SharedBlocksKeyboardBindings.A && buttonPressed <= SharedBlocksKeyboardBindings.Z)
				{
					OnLetterPressed(buttonPressed.ToString());
				}
				break;
			}
		}
	}

	private void OnUpButtonPressed()
	{
		if (!TryReturnToBrowse() && currentScreen != null)
		{
			currentScreen.OnUpPressed();
		}
	}

	private void OnDownButtonPressed()
	{
		if (!TryReturnToBrowse() && currentScreen != null)
		{
			currentScreen.OnDownPressed();
		}
	}

	private void OnSelectButtonPressed()
	{
		if (localState.state == TerminalState.Found && (browseScreen == null || currentScreen != browseScreen))
		{
			OnLoadMapPressed();
		}
		else if (currentScreen != null)
		{
			currentScreen.OnSelectPressed();
		}
	}

	private void OnRandomizeButtonPressed()
	{
		if (IsDriver && !awaitingWebRequest && !isLoadingMap && localState.state != TerminalState.Searching && localState.state != TerminalState.Loading)
		{
			SharedBlocksManager.SharedBlocksMap map;
			if (Time.time < lastRandomLoadTime + loadRandomMapCooldown)
			{
				SetStatusText("PLEASE WAIT BEFORE LOADING ANOTHER RANDOM MAP.");
			}
			else if (!SharedBlocksManager.instance.TryGetRandomPopularMap(out map))
			{
				LoadPopularMapsThenRandomize();
			}
			else
			{
				LoadRandomMap(map);
			}
		}
	}

	private void OnDeleteButtonPressed()
	{
		if (localState.state != TerminalState.Loading && localState.state != TerminalState.Searching)
		{
			SetTerminalState(TerminalState.NoStatus);
		}
		if (currentScreen != null)
		{
			currentScreen.OnDeletePressed();
		}
	}

	private void OnBackButtonPressed()
	{
		if (!(browseScreen == null) && browseLoadView == BrowseLoadView.None)
		{
			showSearchScreen = !showSearchScreen;
			if (!showSearchScreen)
			{
				ClearSelectedMap();
			}
			RefreshActiveScreen();
		}
	}

	private bool TryReturnToBrowse()
	{
		if (browseScreen == null || !showSearchScreen)
		{
			return false;
		}
		OnBackButtonPressed();
		return true;
	}

	private void OnSortStepPressed(bool next)
	{
		if (!TryReturnToBrowse() && !(currentScreen == null))
		{
			if (next)
			{
				currentScreen.OnRightPressed();
			}
			else
			{
				currentScreen.OnLeftPressed();
			}
		}
	}

	private void LoadRandomMapFromSort(SharedBlocksBrowseSort sort)
	{
		SharedBlocksManager instance = SharedBlocksManager.instance;
		if (instance == null)
		{
			SetStatusText("RANDOM MAPS NOT READY.");
		}
		else if (!awaitingWebRequest && !isLoadingMap)
		{
			if (Time.time < lastRandomLoadTime + loadRandomMapCooldown)
			{
				SetStatusText("PLEASE WAIT BEFORE LOADING ANOTHER RANDOM MAP.");
				return;
			}
			if (instance.TryGetRandomBrowseMap(sort, out var map))
			{
				LoadRandomMap(map);
				return;
			}
			hasPendingSortRandom = true;
			pendingSortRandom = sort;
			instance.OnBrowseMapsUpdated -= OnBrowseMapsLoadedForSortRandom;
			instance.OnBrowseMapsUpdated += OnBrowseMapsLoadedForSortRandom;
			SetStatusText("LOADING RANDOM MAP LIST.");
			instance.RequestBrowseMaps(sort);
		}
	}

	private void OnBrowseMapsLoadedForSortRandom(SharedBlocksBrowseSort sort, bool success)
	{
		if (!hasPendingSortRandom || sort != pendingSortRandom)
		{
			return;
		}
		hasPendingSortRandom = false;
		SharedBlocksManager instance = SharedBlocksManager.instance;
		if (instance != null)
		{
			instance.OnBrowseMapsUpdated -= OnBrowseMapsLoadedForSortRandom;
		}
		if (IsDriver && !awaitingWebRequest && !isLoadingMap && !(currentScreen != browseScreen) && browseScreen.CurrentSort == sort && localState.state != TerminalState.Searching && localState.state != TerminalState.Loading)
		{
			if (!success || instance == null || !instance.TryGetRandomBrowseMap(sort, out var map))
			{
				SetStatusText("NO RANDOM MAPS AVAILABLE.");
			}
			else
			{
				LoadRandomMap(map);
			}
		}
	}

	public void ClearSelectedMap()
	{
		if (!awaitingWebRequest && !isLoadingMap)
		{
			selectedMap = null;
			if (localState != null && localState.state == TerminalState.Found)
			{
				SetTerminalState(TerminalState.NoStatus);
			}
		}
	}

	public void LoadBrowseMap(SharedBlocksManager.SharedBlocksMap map)
	{
		if (IsDriver && map != null && !awaitingWebRequest && !isLoadingMap)
		{
			selectedMap = map;
			OnLoadMapPressed();
		}
	}

	private void OnNumberPressed(int number)
	{
		if (currentScreen != null)
		{
			currentScreen.OnNumberPressed(number);
		}
	}

	private void OnLetterPressed(string letter)
	{
		if (currentScreen != null)
		{
			currentScreen.OnLetterPressed(letter);
		}
	}

	private void OnTerminalControlPressed()
	{
		if (isTerminalLocked)
		{
			if (IsDriver)
			{
				if (NetworkSystem.Instance.InRoom)
				{
					linkedTable.builderNetworking.RequestBlocksTerminalControl(locked: false);
				}
				else
				{
					SetTerminalDriver(-2);
				}
			}
		}
		else if (NetworkSystem.Instance.InRoom)
		{
			linkedTable.builderNetworking.RequestBlocksTerminalControl(locked: true);
		}
		else
		{
			SetTerminalDriver(NetworkSystem.Instance.LocalPlayer.ActorNumber);
		}
	}

	public void OnLoadMapPressed(bool isRandom = false)
	{
		string disallowedReason;
		if (!IsDriver)
		{
			if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_NOT_CONTROLLER", out var result, "NOT TERMINAL CONTROLLER"))
			{
				Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for SHARE MY BLOCKS TERMINAL localization [SHARE_BLOCKS_TERMINAL_STATUS_NOT_CONTROLLER]");
			}
			SetStatusText(result);
		}
		else if (currentScreen == null || selectedMap == null)
		{
			if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_NO_SELECTION", out var result2, "NO MAP SELECTED"))
			{
				Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for SHARE MY BLOCKS TERMINAL localization [SHARE_BLOCKS_TERMINAL_STATUS_NO_SELECTION]");
			}
			SetStatusText(result2);
		}
		else if (awaitingWebRequest || isLoadingMap)
		{
			if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_IN_PROGRESS", out var _, "BLOCKS LOAD ALREADY IN PROGRESS"))
			{
				Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for SHARE MY BLOCKS TERMINAL localization [SHARE_BLOCKS_TERMINAL_STATUS_IN_PROGRESS]");
			}
			SetStatusText("BLOCKS LOAD ALREADY IN PROGRESS");
		}
		else if (!CanChangeMapState(load: true, out disallowedReason))
		{
			SetStatusText(disallowedReason);
		}
		else
		{
			if (!(linkedTable != null))
			{
				return;
			}
			if ((Time.time > lastLoadTime + loadMapCooldown) | isRandom)
			{
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_LOADING", out var result4, "LOADING BLOCKS ..."))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for SHARE MY BLOCKS TERMINAL localization [SHARE_BLOCKS_TERMINAL_STATUS_LOADING]");
				}
				if (isRandom)
				{
					GorillaTelemetry.EnqueueTelemetryEvent("sharedblocks_random_button_pressed", new Dictionary<string, object>());
				}
				GorillaTelemetry.EnqueueTelemetryEvent("sharedblocks_map_loaded", new Dictionary<string, object>
				{
					{ "isRandom", isRandom },
					{ "mapID", selectedMap.MapID }
				});
				BeginBrowseLoadView(GetMapDisplayName(selectedMap));
				SetStatusText((!isRandom) ? result4 : "LOADING RANDOM MAP ...");
				isLoadingMap = true;
				lastLoadTime = Time.time;
				linkedTable.LoadSharedMap(selectedMap);
			}
			else
			{
				int num = Mathf.Max(1, Mathf.CeilToInt(lastLoadTime + loadMapCooldown - Time.time));
				string defaultResult = $"PLEASE WAIT {num} SECONDS BEFORE LOADING ANOTHER MAP";
				if (!LocalisationManager.TryGetKeyForCurrentLocale("SHARE_BLOCKS_TERMINAL_STATUS_WAIT", out var result5, defaultResult))
				{
					Debug.LogError("[LOCALIZATION::BUILDER_SCAN_KIOSK] Failed to get key for SHARE MY BLOCKS TERMINAL localization [SHARE_BLOCKS_TERMINAL_STATUS_LOADING]");
				}
				result5 = result5.Replace("{time}", num.ToString());
				SetStatusText(result5);
			}
		}
	}

	private void LoadPopularMapsThenRandomize()
	{
		SharedBlocksManager instance = SharedBlocksManager.instance;
		if (instance == null)
		{
			SetStatusText("RANDOM MAPS NOT READY.");
			return;
		}
		pendingRandomAfterMapsLoaded = true;
		if (!randomMapsRequestInProgress)
		{
			randomMapsRequestInProgress = true;
			instance.OnGetPopularMapsComplete -= OnRandomMapsLoadedForRandomButton;
			instance.OnGetPopularMapsComplete += OnRandomMapsLoadedForRandomButton;
		}
		SetStatusText("LOADING RANDOM MAP LIST.");
		instance.RefreshPopularMapsForRandom();
	}

	private void OnRandomMapsLoadedForRandomButton(bool success)
	{
		SharedBlocksManager instance = SharedBlocksManager.instance;
		if (instance != null)
		{
			instance.OnGetPopularMapsComplete -= OnRandomMapsLoadedForRandomButton;
		}
		randomMapsRequestInProgress = false;
		if (!pendingRandomAfterMapsLoaded)
		{
			return;
		}
		pendingRandomAfterMapsLoaded = false;
		if (IsDriver && !awaitingWebRequest && !isLoadingMap && localState.state != TerminalState.Searching && localState.state != TerminalState.Loading)
		{
			if (!success || instance == null || !instance.TryGetRandomPopularMap(out var map))
			{
				SetStatusText("NO RANDOM MAPS AVAILABLE.");
			}
			else
			{
				LoadRandomMap(map);
			}
		}
	}

	private void LoadRandomMap(SharedBlocksManager.SharedBlocksMap randomMap)
	{
		if (randomMap == null || !SharedBlocksManager.IsMapIDValid(randomMap.MapID))
		{
			SetStatusText("NO VALID RANDOM MAP AVAILABLE.");
			return;
		}
		lastRandomLoadTime = Time.time;
		selectedMap = randomMap;
		Debug.Log("Selected random map: " + randomMap.MapID);
		if (searchScreen != null)
		{
			searchScreen.SetMapCode(selectedMap.MapID);
		}
		OnLoadMapPressed(isRandom: true);
	}

	public bool IsPlayerDriver(Player player)
	{
		return player.ActorNumber == localState.driverID;
	}

	public bool ValidateTerminalControlRequest(bool locked, int playerNumber)
	{
		if (locked && playerNumber == -2)
		{
			return false;
		}
		if (localState.driverID == -2)
		{
			return locked;
		}
		return localState.driverID == playerNumber;
	}

	private void OnDriverNameChanged()
	{
		RefreshDriverNickname();
	}

	public void SetTerminalDriver(int playerNum)
	{
		if (playerNum != -2)
		{
			if (localState.driverID != -2 && localState.driverID != playerNum)
			{
				GTDev.LogWarning($"Shared BlocksTerminal SetTerminalDriver cannot set {playerNum} as driver while {localState.driverID} is driver");
				return;
			}
			localState.driverID = playerNum;
			NetPlayer netPlayerByID = NetworkSystem.Instance.GetNetPlayerByID(playerNum);
			if (netPlayerByID != null && VRRigCache.Instance.TryGetVrrig(netPlayerByID, out var playerRig))
			{
				driverRig = playerRig.Rig;
				driverRig.OnPlayerNameVisibleChanged += OnDriverNameChanged;
			}
			isTerminalLocked = true;
			UpdateTerminalButton();
			RefreshActiveScreen();
			searchScreen.SetInputTextEnabled(IsDriver);
			if (IsDriver && awaitingWebRequest)
			{
				SetTerminalState(TerminalState.Searching);
				searchScreen.SetMapCode(requestedMapID);
			}
			else if (isLoadingMap)
			{
				SetTerminalState(TerminalState.Loading);
				searchScreen.SetMapCode(linkedTable.GetPendingMap());
			}
			else
			{
				SetTerminalState(TerminalState.NoStatus);
			}
		}
		else
		{
			if (driverRig != null)
			{
				driverRig.OnPlayerNameVisibleChanged -= OnDriverNameChanged;
				driverRig = null;
			}
			localState.driverID = -2;
			isTerminalLocked = false;
			ResetBrowseState();
			UpdateTerminalButton();
			SetTerminalState(TerminalState.NoStatus);
			RefreshActiveScreen();
		}
		RefreshDriverNickname();
	}

	private void RefreshDriverNickname()
	{
		StringVariable stringVariable = _currentDriverLoc.StringReference["playerName"] as StringVariable;
		if (localState.driverID == -2)
		{
			currentDriverLabel.gameObject.SetActive(value: false);
			stringVariable.Value = "";
			currentDriverText.text = "";
			currentDriverText.gameObject.SetActive(value: false);
			return;
		}
		bool flag = KIDManager.HasPermissionToUseFeature(EKIDFeatures.Custom_Nametags);
		if (NetworkSystem.Instance.InRoom)
		{
			NetPlayer player = NetworkSystem.Instance.GetPlayer(localState.driverID);
			if ((player != null && useNametags) & flag)
			{
				RigContainer playerRig;
				if (player.IsLocal)
				{
					stringVariable.Value = player.NickName;
					currentDriverText.text = player.NickName;
				}
				else if (VRRigCache.Instance.TryGetVrrig(player, out playerRig))
				{
					stringVariable.Value = playerRig.Rig.playerNameVisible;
					currentDriverText.text = playerRig.Rig.playerNameVisible;
				}
				else
				{
					stringVariable.Value = player.DefaultName;
					currentDriverText.text = player.DefaultName;
				}
			}
			else
			{
				stringVariable.Value = "";
				currentDriverText.text = "";
			}
		}
		else
		{
			stringVariable.Value = ((useNametags & flag) ? NetworkSystem.Instance.LocalPlayer.NickName : NetworkSystem.Instance.LocalPlayer.DefaultName);
			currentDriverText.text = ((useNametags & flag) ? NetworkSystem.Instance.LocalPlayer.NickName : NetworkSystem.Instance.LocalPlayer.DefaultName);
		}
		currentDriverLabel.gameObject.SetActive(value: true);
	}

	public bool ValidateLoadMapRequest(string mapID, int playerNum)
	{
		if (playerNum != localState.driverID)
		{
			return false;
		}
		if (!AreAllPlayersInLobby())
		{
			return false;
		}
		return SharedBlocksManager.IsMapIDValid(mapID);
	}

	private void OnJoinedRoom()
	{
		cachedLocalPlayerID = NetworkSystem.Instance.LocalPlayer.ActorNumber;
		ResetTerminalControl();
	}

	private void OnReturnedToSinglePlayer()
	{
		if (localState.driverID != cachedLocalPlayerID)
		{
			ResetTerminalControl();
		}
		else
		{
			localState.driverID = NetworkSystem.Instance.LocalPlayer.ActorNumber;
		}
		cachedLocalPlayerID = -1;
	}

	public void ResetTerminalControl()
	{
		localState.driverID = -2;
		isTerminalLocked = false;
		selectedMap = null;
		if (SharedBlocksManager.instance != null)
		{
			SharedBlocksManager.instance.OnGetPopularMapsComplete -= OnRandomMapsLoadedForRandomButton;
		}
		pendingRandomAfterMapsLoaded = false;
		randomMapsRequestInProgress = false;
		ResetBrowseState();
		SetTerminalState(TerminalState.NoStatus);
		RefreshActiveScreen();
		UpdateTerminalButton();
	}

	private void UpdateTerminalButton()
	{
		terminalControlButton.isOn = isTerminalLocked;
		terminalControlButton.UpdateColor();
	}

	private void OnSharedBlocksMapLoaded(string mapID)
	{
		if (!IsDriver)
		{
			searchScreen.SetMapCode(mapID);
		}
		bool flag = SharedBlocksManager.IsMapIDValid(mapID);
		if (flag)
		{
			SetTerminalState(TerminalState.LoadSuccess);
		}
		else if (localState.state != TerminalState.LoadFail)
		{
			SetTerminalState(TerminalState.LoadFail);
		}
		isLoadingMap = false;
		ShowBrowseLoadResult(flag, null);
	}

	private void OnSharedBlocksMapLoadFailed(string message)
	{
		SetTerminalState(TerminalState.LoadFail);
		SetStatusText(message);
		isLoadingMap = false;
		ShowBrowseLoadResult(success: false, message);
	}

	private void OnSharedBlocksMapLoadStart()
	{
		if (!(linkedTable == null) && !IsDriver)
		{
			string pendingMap = linkedTable.GetPendingMap();
			searchScreen.SetMapCode(pendingMap);
			if (SharedBlocksManager.IsMapIDValid(pendingMap))
			{
				BeginBrowseLoadView(GetMapNameForID(pendingMap));
			}
			SetTerminalState(TerminalState.Loading);
			isLoadingMap = true;
			lastLoadTime = Time.time;
		}
	}
}
