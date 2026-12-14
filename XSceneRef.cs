using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct XSceneRef
{
	public SceneIndex TargetScene;

	public int TargetID;

	private XSceneRefTarget cached;

	private bool didCache;

	public bool TryResolve(out XSceneRefTarget result)
	{
		if (TargetID == 0)
		{
			result = null;
			return true;
		}
		if (didCache && cached != null)
		{
			result = cached;
			return true;
		}
		if (!XSceneRefGlobalHub.TryResolve(TargetScene, TargetID, out var result2))
		{
			result = null;
			return false;
		}
		cached = result2;
		didCache = true;
		result = result2;
		return true;
	}

	public bool TryResolve(out GameObject result)
	{
		if (TryResolve(out XSceneRefTarget result2))
		{
			result = ((result2 == null) ? null : result2.gameObject);
			return true;
		}
		result = null;
		return false;
	}

	public bool TryResolve<T>(out T result) where T : Component
	{
		if (TryResolve(out XSceneRefTarget result2))
		{
			result = ((result2 == null) ? null : result2.GetComponent<T>());
			return true;
		}
		result = null;
		return false;
	}

	public void AddCallbackOnLoad(Action callback)
	{
		TargetScene.AddCallbackOnSceneLoad(callback);
	}

	public void RemoveCallbackOnLoad(Action callback)
	{
		TargetScene.RemoveCallbackOnSceneLoad(callback);
	}

	public void AddCallbackOnUnload(Action callback)
	{
		TargetScene.AddCallbackOnSceneUnload(callback);
	}

	public void RemoveCallbackOnUnload(Action callback)
	{
		TargetScene.RemoveCallbackOnSceneUnload(callback);
	}
}
[Serializable]
public class XSceneRef<T> where T : Component
{
	[Tooltip("Set when the target is in the same scene or prefab as the owner")]
	[SerializeField]
	private T local;

	[Tooltip("Set when the target is in another scene")]
	[SerializeField]
	private XSceneRef reference;

	[Tooltip("Which T on the cross-scene target, when it has more than one")]
	[SerializeField]
	private int componentIndex;

	[NonSerialized]
	private T _cached;

	[NonSerialized]
	private int _cachedTargetID;

	[NonSerialized]
	private int _cachedComponentIndex;

	private static readonly List<T> s_components = new List<T>();

	public bool IsLocal => local;

	public bool IsCrossScene
	{
		get
		{
			if (!IsLocal)
			{
				return reference.TargetID != 0;
			}
			return false;
		}
	}

	public bool IsSet
	{
		get
		{
			if (!IsLocal)
			{
				return reference.TargetID != 0;
			}
			return true;
		}
	}

	public XSceneRef Reference => reference;

	public SceneIndex TargetScene => reference.TargetScene;

	public int ComponentIndex => componentIndex;

	public T Value
	{
		get
		{
			if (!TryGet(out var result))
			{
				return null;
			}
			return result;
		}
	}

	public XSceneRef()
	{
	}

	public XSceneRef(T local)
	{
		this.local = local;
	}

	public bool TryGet(out T result)
	{
		if ((bool)local)
		{
			result = local;
			return true;
		}
		if ((bool)_cached && _cachedTargetID == reference.TargetID && _cachedComponentIndex == componentIndex)
		{
			result = _cached;
			return true;
		}
		_cached = null;
		result = null;
		if (reference.TargetID == 0 || !reference.TryResolve(out XSceneRefTarget result2) || !result2)
		{
			return false;
		}
		result = GetComponent(result2.gameObject, componentIndex);
		if (!result)
		{
			return false;
		}
		_cached = result;
		_cachedTargetID = reference.TargetID;
		_cachedComponentIndex = componentIndex;
		return true;
	}

	public static T GetComponent(GameObject target, int index)
	{
		if (index <= 0)
		{
			return target.GetComponent<T>();
		}
		target.GetComponents(s_components);
		T result;
		if (index < s_components.Count)
		{
			result = s_components[index];
		}
		else
		{
			result = ((s_components.Count > 0) ? s_components[0] : null);
		}
		s_components.Clear();
		return result;
	}

	public void AddCallbackOnLoad(Action callback)
	{
		if (IsCrossScene)
		{
			reference.AddCallbackOnLoad(callback);
		}
	}

	public void RemoveCallbackOnLoad(Action callback)
	{
		if (IsCrossScene)
		{
			reference.RemoveCallbackOnLoad(callback);
		}
	}

	public void AddCallbackOnUnload(Action callback)
	{
		if (IsCrossScene)
		{
			reference.AddCallbackOnUnload(callback);
		}
	}

	public void RemoveCallbackOnUnload(Action callback)
	{
		if (IsCrossScene)
		{
			reference.RemoveCallbackOnUnload(callback);
		}
	}
}
