using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(TransferrableObject))]
public class TransferrableObjectHandDetector : MonoBehaviour
{
	[SerializeField]
	private UnityEvent OnRightHandLocal;

	[SerializeField]
	private UnityEvent OnLeftHandLocal;

	[SerializeField]
	private UnityEvent OnRightHandShared;

	[SerializeField]
	private UnityEvent OnLeftHandShared;

	private TransferrableObject _transferrableObject;

	private void Awake()
	{
		_transferrableObject = GetComponent<TransferrableObject>();
	}

	public void FireEvent()
	{
		if (_transferrableObject.InRightHand())
		{
			if (_transferrableObject.wasHeldLocal)
			{
				OnRightHandLocal?.Invoke();
			}
			if (_transferrableObject.wasHeldShared)
			{
				OnRightHandShared?.Invoke();
			}
		}
		else if (_transferrableObject.InLeftHand())
		{
			if (_transferrableObject.wasHeldLocal)
			{
				OnLeftHandLocal?.Invoke();
			}
			if (_transferrableObject.wasHeldShared)
			{
				OnLeftHandShared?.Invoke();
			}
		}
	}
}
