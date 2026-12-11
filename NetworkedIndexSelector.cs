using Photon.Pun;
using UnityEngine;
using UnityEngine.Events;

public class NetworkedIndexSelector : NetworkComponent
{
	[Tooltip("Number of entries to choose from. Owners of the list can set EntryCount at runtime (before Start).")]
	[SerializeField]
	[Min(0f)]
	private int entryCount;

	[Tooltip("The authority picks a random entry as soon as it starts, if nothing has been picked yet")]
	[SerializeField]
	private bool selectOnStart = true;

	[Tooltip("Random picks never repeat the current entry (when there's more than one)")]
	[SerializeField]
	private bool avoidRepeat;

	[Tooltip("If set, the authority only sends a selection to other clients when Publish() is called")]
	[SerializeField]
	private bool manualPublish;

	[Tooltip("Triggers on every client with the selected index, including late joiners catching up")]
	public UnityEvent<int> OnEntrySelected;

	private int _index = -1;

	private int _version;

	private int _pendingIndex = -1;

	private bool _hasPendingPublish;

	private bool _started;

	public bool HasAuthority
	{
		get
		{
			if (PhotonNetwork.InRoom)
			{
				return base.IsMine;
			}
			return true;
		}
	}

	public int SelectedIndex
	{
		get
		{
			if (!_hasPendingPublish)
			{
				return _index;
			}
			return _pendingIndex;
		}
	}

	public int EntryCount
	{
		get
		{
			return entryCount;
		}
		set
		{
			entryCount = Mathf.Max(0, value);
		}
	}

	protected override void Start()
	{
		base.Start();
		_started = true;
		if (_version != 0 && IsValidIndex(_index))
		{
			OnEntrySelected?.Invoke(_index);
		}
		else if (HasAuthority && selectOnStart)
		{
			SelectRandom();
		}
	}

	public void SelectRandom()
	{
		if (entryCount <= 0)
		{
			return;
		}
		int selectedIndex = SelectedIndex;
		int num;
		if (avoidRepeat && entryCount > 1 && IsValidIndex(selectedIndex))
		{
			num = Random.Range(0, entryCount - 1);
			if (num >= selectedIndex)
			{
				num++;
			}
		}
		else
		{
			num = Random.Range(0, entryCount);
		}
		Select(num);
	}

	public void Select(int index)
	{
		if (!HasAuthority)
		{
			return;
		}
		if (!IsValidIndex(index))
		{
			Debug.LogError($"{base.name}: invalid selection index {index} (entry count {entryCount})", this);
			return;
		}
		_pendingIndex = index;
		_hasPendingPublish = true;
		OnEntrySelected?.Invoke(index);
		if (!manualPublish)
		{
			Publish();
		}
	}

	public void Publish()
	{
		if (HasAuthority && _hasPendingPublish)
		{
			_hasPendingPublish = false;
			_index = _pendingIndex;
			_version++;
		}
	}

	private bool IsValidIndex(int index)
	{
		if (index >= 0)
		{
			return index < entryCount;
		}
		return false;
	}

	protected override void WriteDataPUN(PhotonStream stream, PhotonMessageInfo info)
	{
		stream.SendNext(_index);
		stream.SendNext(_version);
	}

	protected override void ReadDataPUN(PhotonStream stream, PhotonMessageInfo info)
	{
		if (info.Sender != info.photonView.Owner)
		{
			return;
		}
		int num = (int)stream.ReceiveNext();
		int num2 = (int)stream.ReceiveNext();
		if (_index != num || _version != num2)
		{
			_index = num;
			_version = num2;
			_hasPendingPublish = false;
			if (_started && IsValidIndex(num))
			{
				OnEntrySelected?.Invoke(num);
			}
		}
	}
}
