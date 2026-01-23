//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using UnityEngine.InputSystem;
using BridgeSystem.Utils;
namespace BridgeSystem.Core
{
	public sealed class IdleState : IPlacementState
	{
		private readonly BridgeManager _manager;

		public IdleState(BridgeManager manager)
		{
			_manager = manager;
		}

		public void Enter() { }
		public void Exit() { }
		public void HandlePointerMove(Vector2 screenPosition) { }
		
		public void HandlePlacementClick(Vector3 position)
		{
			Camera cam = _manager.InputManager.MainCamera;
			if (cam == null) return;

			Vector2 mousePos = Mouse.current.position.ReadValue();
			if (BridgeRaycastHelper.TryGetBridgeHit(cam, mousePos, _manager.InputManager.BridgeLayer, out RaycastHit hit))
			{
				var bridge = hit.collider.GetComponentInParent<BridgeInstance>();
				if (bridge != null)
				{
					float distToA = Vector3.Distance(hit.point, bridge.PointA);
					float distToB = Vector3.Distance(hit.point, bridge.PointB);

					float startThreshold = _manager.Config.StartDims.length;
					float endThreshold = _manager.Config.EndDims.length;

					//-- To prevent jumping, we need the floor position at the exact moment of click
					//-- to calculate a valid world-space offset
					if (!_manager.InputManager.TryGetMouseFloorPosition(out Vector3 mouseFloorPos)) return;

					//-- If clicked close enough to Start, move Start point (pivot around B)
					if (distToA <= startThreshold)
					{
						if (BridgeAudioManager.Instance != null) BridgeAudioManager.Instance.Play("UI_Click");
						
						//-- Calculate offset: Logical Point - Mouse Floor Position
						Vector3 offset = bridge.PointA - mouseFloorPos;
						offset.y = 0; 
						_manager.StartEdit(bridge, true, offset);
					}
					//-- If clicked close enough to End, move End point (pivot around A)
					else if (distToB <= endThreshold)
					{
						if (BridgeAudioManager.Instance != null) BridgeAudioManager.Instance.Play("UI_Click");
						
						//-- Calculate offset: Logical Point - Mouse Floor Position
						Vector3 offset = bridge.PointB - mouseFloorPos;
						offset.y = 0;
						_manager.StartEdit(bridge, false, offset);
					}
				}
			}
		}

		public void HandleCancel() { }
		public void OnDrawGizmos() { }
	}
}