using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace GorillaTagScripts.Builder;

public class SharedBlocksScreenBrowse : SharedBlocksScreen, IGorillaSliceableSimple
{
	[SerializeField]
	private TMP_Text sortTitleText;

	[SerializeField]
	private TMP_Text listText;

	[SerializeField]
	private TMP_Text pageText;

	[SerializeField]
	private TMP_Text loadedMap;

	[SerializeField]
	private TMP_Text playerCountText;

	[SerializeField]
	private TMP_Text playersInLobbyWarning;

	[SerializeField]
	private int mapsPerPage = 8;

	[SerializeField]
	private TMP_Text statusText;

	[SerializeField]
	private float statusSeconds = 4f;

	private bool updating;

	private bool statusVisible;

	private float statusHideTime;

	private SharedBlocksBrowseSort currentSort;

	private int cursorIndex;

	private bool lastRequestFailed;

	private bool isShown;

	private readonly StringBuilder sb = new StringBuilder();

	public SharedBlocksBrowseSort CurrentSort => currentSort;

	private int MapsPerPage => Mathf.Max(1, mapsPerPage);

	private int CurrentPage => cursorIndex / MapsPerPage;

	public override void Show()
	{
		base.Show();
		if (!isShown)
		{
			isShown = true;
			if (SharedBlocksManager.instance != null)
			{
				SharedBlocksManager.instance.OnBrowseMapsUpdated += OnBrowseMapsUpdated;
			}
		}
		BuilderTable table = terminal.GetTable();
		if (table != null)
		{
			table.OnMapLoaded.RemoveListener(OnMapLoaded);
			table.OnMapCleared.RemoveListener(OnMapCleared);
			table.OnMapLoaded.AddListener(OnMapLoaded);
			table.OnMapCleared.AddListener(OnMapCleared);
			OnMapLoaded(table.GetCurrentMapID());
		}
		RefreshPlayerCounter();
		RequestCurrentSort();
		DrawScreen();
	}

	public override void Hide()
	{
		if (isShown)
		{
			isShown = false;
			if (SharedBlocksManager.instance != null)
			{
				SharedBlocksManager.instance.OnBrowseMapsUpdated -= OnBrowseMapsUpdated;
			}
		}
		BuilderTable table = terminal.GetTable();
		if (table != null)
		{
			table.OnMapLoaded.RemoveListener(OnMapLoaded);
			table.OnMapCleared.RemoveListener(OnMapCleared);
		}
		HideStatus();
		base.Hide();
	}

	public bool ShowStatus(string text)
	{
		if (statusText == null)
		{
			return false;
		}
		statusText.text = text;
		statusText.gameObject.SetActive(value: true);
		statusVisible = true;
		statusHideTime = Time.time + statusSeconds;
		RefreshPlayerCounter();
		return true;
	}

	private void HideStatus()
	{
		if (statusText != null)
		{
			statusText.gameObject.SetActive(value: false);
		}
		statusVisible = false;
		RefreshPlayerCounter();
	}

	private void OnDestroy()
	{
		if (isShown && SharedBlocksManager.instance != null)
		{
			SharedBlocksManager.instance.OnBrowseMapsUpdated -= OnBrowseMapsUpdated;
		}
	}

	public void OnEnable()
	{
		if (!updating)
		{
			GorillaSlicerSimpleManager.RegisterSliceable(this, GorillaSlicerSimpleManager.UpdateStep.LateUpdate);
			updating = true;
		}
		RefreshPlayerCounter();
		RoomSystem.PlayersChangedEvent += new Action(RefreshPlayerCounter);
	}

	public void OnDisable()
	{
		if (updating)
		{
			GorillaSlicerSimpleManager.UnregisterSliceable(this, GorillaSlicerSimpleManager.UpdateStep.LateUpdate);
			updating = false;
		}
		RoomSystem.PlayersChangedEvent -= new Action(RefreshPlayerCounter);
	}

	public void SliceUpdate()
	{
		if (statusVisible && Time.time >= statusHideTime)
		{
			HideStatus();
		}
		else
		{
			RefreshPlayerCounter();
		}
	}

	private void RefreshPlayerCounter()
	{
		if (!(terminal == null))
		{
			terminal.RefreshLobbyCount();
			if (playerCountText != null)
			{
				playerCountText.text = terminal.GetLobbyText();
			}
			if (playersInLobbyWarning != null)
			{
				playersInLobbyWarning.gameObject.SetActive(!statusVisible && !terminal.AreAllPlayersInLobby());
			}
		}
	}

	private void OnMapLoaded(string mapID)
	{
		if (loadedMap != null)
		{
			loadedMap.text = SharedBlocksTerminal.GetLoadedMapText(mapID, SharedBlocksTerminal.GetMapNameForID(mapID));
		}
	}

	private void OnMapCleared()
	{
		OnMapLoaded(null);
	}

	public void SetSort(SharedBlocksBrowseSort sort)
	{
		currentSort = sort;
		cursorIndex = 0;
		if (terminal != null)
		{
			terminal.ClearSelectedMap();
		}
		if (isShown)
		{
			RequestCurrentSort();
			DrawScreen();
		}
	}

	public void ResetBrowse()
	{
		SetSort(SharedBlocksBrowseSort.TopAllTimeDecay);
	}

	public override void OnLeftPressed()
	{
		StepSort(-1);
	}

	public override void OnRightPressed()
	{
		StepSort(1);
	}

	private void StepSort(int step)
	{
		SharedBlocksManager instance = SharedBlocksManager.instance;
		IReadOnlyList<SharedBlocksBrowseSortConfig> readOnlyList = ((instance != null) ? instance.BrowseSorts : null);
		if (readOnlyList == null || readOnlyList.Count == 0)
		{
			return;
		}
		int num = 0;
		for (int i = 0; i < readOnlyList.Count; i++)
		{
			if (readOnlyList[i] != null && readOnlyList[i].sort == currentSort)
			{
				num = i;
				break;
			}
		}
		int index = ((num + step) % readOnlyList.Count + readOnlyList.Count) % readOnlyList.Count;
		if (readOnlyList[index] != null)
		{
			SetSort(readOnlyList[index].sort);
		}
	}

	public override void OnUpPressed()
	{
		if (cursorIndex > 0)
		{
			cursorIndex--;
			DrawScreen();
		}
	}

	public override void OnDownPressed()
	{
		if (cursorIndex < GetMaps().Count - 1)
		{
			cursorIndex++;
			DrawScreen();
		}
	}

	public override void OnNumberPressed(int number)
	{
		int num = ((number == 0) ? 9 : (number - 1));
		if (num != cursorIndex && num < GetMaps().Count)
		{
			cursorIndex = num;
			DrawScreen();
		}
	}

	public override void OnSelectPressed()
	{
		IReadOnlyList<SharedBlocksManager.SharedBlocksMap> maps = GetMaps();
		if (cursorIndex >= 0 && cursorIndex < maps.Count)
		{
			terminal.LoadBrowseMap(maps[cursorIndex]);
		}
	}

	private void RequestCurrentSort()
	{
		lastRequestFailed = false;
		if (SharedBlocksManager.instance != null)
		{
			SharedBlocksManager.instance.RequestBrowseMaps(currentSort);
		}
	}

	private void OnBrowseMapsUpdated(SharedBlocksBrowseSort sort, bool success)
	{
		if (sort == currentSort)
		{
			lastRequestFailed = !success;
			cursorIndex = Mathf.Clamp(cursorIndex, 0, Mathf.Max(0, GetMaps().Count - 1));
			DrawScreen();
		}
	}

	private IReadOnlyList<SharedBlocksManager.SharedBlocksMap> GetMaps()
	{
		if (SharedBlocksManager.instance == null)
		{
			return Array.Empty<SharedBlocksManager.SharedBlocksMap>();
		}
		return SharedBlocksManager.instance.GetBrowseMaps(currentSort);
	}

	private int GetPageCount()
	{
		int count = GetMaps().Count;
		return Mathf.Max(1, (count + MapsPerPage - 1) / MapsPerPage);
	}

	private void DrawScreen()
	{
		if (ApplicationQuittingState.IsQuitting)
		{
			return;
		}
		SharedBlocksManager instance = SharedBlocksManager.instance;
		string text = currentSort.ToString();
		if (instance != null && instance.TryGetBrowseSortConfig(currentSort, out var config))
		{
			text = config.label;
		}
		sortTitleText.text = "< " + text + " >";
		IReadOnlyList<SharedBlocksManager.SharedBlocksMap> maps = GetMaps();
		bool flag = instance != null && instance.IsBrowseRequestInProgress(currentSort);
		sb.Clear();
		if (maps.Count == 0)
		{
			if (flag)
			{
				sb.Append("LOADING MAPS...");
			}
			else if (lastRequestFailed)
			{
				sb.Append("COULD NOT LOAD MAPS");
			}
			else
			{
				sb.Append("NO MAPS FOUND");
			}
		}
		else
		{
			int num = CurrentPage * MapsPerPage;
			int num2 = Mathf.Min(num + MapsPerPage, maps.Count);
			for (int i = num; i < num2; i++)
			{
				sb.Append((i == cursorIndex) ? "> " : "  ");
				sb.Append(i + 1);
				sb.Append(". ");
				sb.Append(SharedBlocksTerminal.GetMapDisplayName(maps[i]));
				sb.Append('\n');
			}
		}
		listText.text = sb.ToString();
		if (pageText != null)
		{
			int pageCount = GetPageCount();
			pageText.gameObject.SetActive(pageCount > 1);
			pageText.text = $"{CurrentPage + 1} / {pageCount}";
		}
	}
}
