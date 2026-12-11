using UnityEngine;

[AddComponentMenu("Gorilla Tag/XScene/XScene Event Sender")]
public class XSceneEventSender : MonoBehaviour
{
	[SerializeField]
	private XSceneEvent xSceneEvent = new XSceneEvent();

	public XSceneEvent Event => xSceneEvent;

	public void Invoke()
	{
		xSceneEvent.Invoke(this);
	}
}
public abstract class XSceneEventSender<T> : MonoBehaviour
{
	[SerializeField]
	private XSceneEvent<T> xSceneEvent = new XSceneEvent<T>();

	public XSceneEvent<T> Event => xSceneEvent;

	public void Invoke(T value)
	{
		xSceneEvent.Invoke(value, this);
	}
}
