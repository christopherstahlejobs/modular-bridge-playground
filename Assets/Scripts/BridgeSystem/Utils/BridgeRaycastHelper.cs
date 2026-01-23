//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
namespace BridgeSystem.Utils
{
	public static class BridgeRaycastHelper
	{
		private static readonly RaycastHit[] _floorHitBuffer = new RaycastHit[1];
		private static readonly RaycastHit[] _bridgeHitBuffer = new RaycastHit[1];

		public static bool TryGetFloorPosition(Camera camera, Vector2 screenPosition, LayerMask floorLayer, out Vector3 position)
		{
			if (camera == null)
			{
				position = Vector3.zero;
				return false;
			}

			Ray ray = camera.ScreenPointToRay(screenPosition);
			if (Physics.RaycastNonAlloc(ray, _floorHitBuffer, camera.farClipPlane, floorLayer) > 0)
			{
				position = _floorHitBuffer[0].point;
				return true;
			}

			position = Vector3.zero;
			return false;
		}

		public static bool TryGetBridgeHit(Camera camera, Vector2 screenPosition, LayerMask bridgeLayer, out RaycastHit hit)
		{
			if (camera == null)
			{
				hit = default;
				return false;
			}

			Ray ray = camera.ScreenPointToRay(screenPosition);
			if (Physics.RaycastNonAlloc(ray, _bridgeHitBuffer, camera.farClipPlane, bridgeLayer) > 0)
			{
				hit = _bridgeHitBuffer[0];
				return true;
			}

			hit = default;
			return false;
		}
	}
}