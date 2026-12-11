using System;
using GorillaTagScripts;

public class TieredCosmeticGiftSubs : ITieredCosmeticKind
{
	private readonly VRRig _parentRig;

	private int _count;

	public bool IsDirty { get; set; } = true;

	public TieredCosmeticGiftSubs(VRRig parentRig)
	{
		_parentRig = parentRig;
		_count = ReadCount();
	}

	public void ConnectEvents()
	{
		SubscriptionManager.OnSubscriptionData = (Action)Delegate.Combine(SubscriptionManager.OnSubscriptionData, new Action(Refresh));
		SubscriptionManager.OnLocalSubscriptionData = (Action)Delegate.Combine(SubscriptionManager.OnLocalSubscriptionData, new Action(Refresh));
		SubscriptionGifting.OnGiftsDeployed = (Action<int, NetPlayer>)Delegate.Combine(SubscriptionGifting.OnGiftsDeployed, new Action<int, NetPlayer>(OnGiftsDeployed));
	}

	public void DisconnectEvents()
	{
		SubscriptionManager.OnSubscriptionData = (Action)Delegate.Remove(SubscriptionManager.OnSubscriptionData, new Action(Refresh));
		SubscriptionManager.OnLocalSubscriptionData = (Action)Delegate.Remove(SubscriptionManager.OnLocalSubscriptionData, new Action(Refresh));
		SubscriptionGifting.OnGiftsDeployed = (Action<int, NetPlayer>)Delegate.Remove(SubscriptionGifting.OnGiftsDeployed, new Action<int, NetPlayer>(OnGiftsDeployed));
	}

	public int FetchValue()
	{
		return _count;
	}

	private int ReadCount()
	{
		if (!_parentRig.isLocal)
		{
			return SubscriptionManager.GetSubscriptionDetails(_parentRig).giftsPurchased;
		}
		return SubscriptionManager.LocalSubGiftCounts?.Purchased ?? 0;
	}

	private void Refresh()
	{
		int num = ReadCount();
		if (num > _count)
		{
			_count = num;
			IsDirty = true;
		}
	}

	private void OnGiftsDeployed(int count, NetPlayer? player)
	{
		if (player != null && _parentRig.Creator != null && _parentRig.Creator.ActorNumber == player.ActorNumber)
		{
			Refresh();
		}
	}
}
