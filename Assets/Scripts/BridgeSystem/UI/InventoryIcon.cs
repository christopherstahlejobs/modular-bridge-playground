//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using UnityEngine.EventSystems;
using System;
namespace BridgeSystem.UI
{
	/// <summary>
	/// Simple inventory icon for the bridge. 
	/// </summary>
	public sealed class InventoryIcon : MonoBehaviour, IPointerClickHandler
	{
		public event Action OnClicked;

		public void OnPointerClick(PointerEventData eventData)
		{
			OnClicked?.Invoke();
		}
	}
}