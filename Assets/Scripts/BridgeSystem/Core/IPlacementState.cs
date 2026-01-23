//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
namespace BridgeSystem.Core
{
	public interface IPlacementState
	{
		void Enter();
		void Exit();
		void HandlePointerMove(Vector2 screenPosition);
		void HandlePlacementClick(Vector3 position);
		void HandleCancel();
		void OnDrawGizmos();
	}
}