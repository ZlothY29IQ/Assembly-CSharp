using UnityEngine;
using UnityEngine.Events;

[AddComponentMenu("Gorilla Tag/XScene/XScene Event Receiver")]
public class XSceneEventReceiver : MonoBehaviour
{
	[Tooltip("Fires when an XSceneEvent targeting this receiver is invoked")]
	[SerializeField]
	private UnityEvent onReceived = new UnityEvent();

	public void Invoke()
	{
		onReceived?.Invoke();
	}
}
public abstract class XSceneEventReceiver<T> : MonoBehaviour
{
	[Tooltip("Fires with the value when an XSceneEvent targeting this receiver is invoked")]
	[SerializeField]
	private UnityEvent<T> onReceived = new UnityEvent<T>();

	public void Invoke(T value)
	{
		onReceived?.Invoke(value);
	}
}
