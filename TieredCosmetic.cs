using System;
using GorillaLocomotion;
using UnityEngine;

public class TieredCosmetic : MonoBehaviour, IGorillaSliceableSimple
{
	[Serializable]
	public enum Kind
	{
		Unset = 0,
		GiftSubs = 2
	}

	[Serializable]
	public struct TieredGameObject
	{
		public GameObject gameObject;

		public int minValue;

		public int maxValue;

		public bool requireCurrentSubscription;
	}

	[SerializeField]
	private Kind _kind;

	[SerializeField]
	private TieredGameObject[] _tieredGameObjects = Array.Empty<TieredGameObject>();

	private int? _value;

	private int _selectedIndex = -1;

	private VRRig? _parentRig;

	private ITieredCosmeticKind? _internal;

	private void OnEnable()
	{
		if (_kind == Kind.Unset)
		{
			Debug.LogError("No kind set for TieredCosmetic " + base.gameObject.name);
			UnityEngine.Object.Destroy(this);
			return;
		}
		if (_parentRig == null)
		{
			VRRig vRRig = GetComponentInParent<VRRig>();
			if (vRRig == null)
			{
				if (GetComponentInParent<GTPlayer>() == null)
				{
					return;
				}
				vRRig = VRRig.LocalRig;
			}
			_parentRig = vRRig;
		}
		if (_kind == Kind.GiftSubs)
		{
			TieredCosmeticGiftSubs tieredCosmeticGiftSubs = new TieredCosmeticGiftSubs(_parentRig);
			_internal = tieredCosmeticGiftSubs;
			if (_internal == null)
			{
				throw new NullReferenceException();
			}
			_internal.ConnectEvents();
			_value = _internal.FetchValue();
			CalculateSelectedIndex();
			ActivateSelectedIndex();
			GorillaSlicerSimpleManager.RegisterSliceable(this);
			return;
		}
		throw new NotImplementedException();
	}

	private void OnDisable()
	{
		_internal?.DisconnectEvents();
		GorillaSlicerSimpleManager.UnregisterSliceable(this);
	}

	public void SliceUpdate()
	{
		ITieredCosmeticKind tieredCosmeticKind = _internal;
		if (tieredCosmeticKind != null && tieredCosmeticKind.IsDirty)
		{
			_value = _internal.FetchValue();
			_internal.IsDirty = false;
			CalculateSelectedIndex();
			ActivateSelectedIndex();
		}
	}

	private void CalculateSelectedIndex()
	{
		_selectedIndex = -1;
		for (int i = 0; i < _tieredGameObjects.Length; i++)
		{
			TieredGameObject tieredGameObject = _tieredGameObjects[i];
			if (tieredGameObject.minValue <= _value && tieredGameObject.maxValue >= _value)
			{
				_selectedIndex = i;
				break;
			}
		}
	}

	private void ActivateSelectedIndex()
	{
		if (!IsSelectedIndexLegal())
		{
			Debug.LogError($"Illegal selected index {_selectedIndex}");
		}
		for (int i = 0; i < _tieredGameObjects.Length; i++)
		{
			_tieredGameObjects[i].gameObject.SetActive(_selectedIndex == i);
		}
	}

	private bool IsSelectedIndexLegal()
	{
		if (_selectedIndex >= 0)
		{
			return _selectedIndex < _tieredGameObjects.Length;
		}
		return false;
	}

	private void ClampSelectedIndex()
	{
		if (_selectedIndex < 0)
		{
			_selectedIndex = 0;
		}
		else if (_selectedIndex >= _tieredGameObjects.Length)
		{
			_selectedIndex = _tieredGameObjects.Length - 1;
		}
	}

	private void DebugIncreaseTier()
	{
		_selectedIndex++;
		ClampSelectedIndex();
		ActivateSelectedIndex();
	}

	private void DebugDecreaseTier()
	{
		_selectedIndex--;
		ClampSelectedIndex();
		ActivateSelectedIndex();
	}

	private void DebugClearTier()
	{
		_selectedIndex = -1;
		TieredGameObject[] tieredGameObjects = _tieredGameObjects;
		for (int i = 0; i < tieredGameObjects.Length; i++)
		{
			tieredGameObjects[i].gameObject.SetActive(value: true);
		}
	}
}
