//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using UnityEngine.InputSystem;
using BridgeSystem.Utils;
namespace BridgeSystem.Core
{
	/// <summary>
	/// FSM State: Bridge is selected and following the mouse.
	/// Point A is not yet set.
	/// </summary>
	public sealed class SelectingState : IPlacementState
	{
		private readonly BridgeManager _manager;
		private BridgeInstance _preview;

		//-- Cached physics values
		private int _bridgeLayerMask;
		private float _bridgeWidth;
		private float _collisionMultiplier;
		private Vector3 _verticalOffset;
		private Camera _mainCamera;
		private LayerMask _floorLayer;

		//-- Gizmo values
		private Vector3 _gizmoPos;
		private float _gizmoRadius;
		private bool _gizmoBlocked;

		public SelectingState(BridgeManager manager)
		{
			_manager = manager;
		}

		public void Enter()
		{
			if (BridgeAudioManager.Instance != null)
			{
				BridgeAudioManager.Instance.Play("UI_Click");
			}

			_preview = _manager.PreviewContainer;
			if (_preview == null) return;

			_bridgeLayerMask = _manager.InputManager.BridgeLayer.value;
			_bridgeWidth = _manager.Config.BridgeWidth;
			_collisionMultiplier = _manager.Config.CollisionRadiusMultiplier;
			_verticalOffset = Vector3.up * _manager.Config.VerticalOffset;
			_floorLayer = _manager.InputManager.FloorLayer;
			_mainCamera = _manager.InputManager.MainCamera;

			_preview.ResetBridge();
			_preview.SetActive(true);
			_manager.SetActiveBridge(_preview);

			Vector2 mousePos = Mouse.current.position.ReadValue();
			if (_mainCamera != null && BridgeRaycastHelper.TryGetFloorPosition(_mainCamera, mousePos, _floorLayer, out Vector3 pos))
			{
				HandlePointerMove(mousePos);
			}
		}

		public void Exit() { }

		public void HandlePointerMove(Vector2 screenPosition)
		{
			if (_preview == null) return;
			if (_mainCamera == null) return;

			if (!BridgeRaycastHelper.TryGetFloorPosition(_mainCamera, screenPosition, _floorLayer, out Vector3 position))
			{
				return;
			}

			position.y += _manager.Config.BaseHeight;

			//-- Check if the starting position is obstructed
			Vector3 checkPos = position + _verticalOffset;
			float radius = _bridgeWidth * _collisionMultiplier;
			bool isBlocked = Physics.CheckSphere(checkPos, radius, _bridgeLayerMask);
				
			_preview.SetObstructed(isBlocked);

			//-- Update gizmo data
			_gizmoPos = checkPos;
			_gizmoRadius = radius;
			_gizmoBlocked = isBlocked;

			//-- Position the container at the mouse
			_preview.transform.position = position;
				
			//-- Update bridge with zero distance to force placement of just the start piece
			_preview.UpdateBridge(position, position);
		}

		public void HandlePlacementClick(Vector3 position)
		{
			if (_preview != null && _preview.IsObstructed)
			{
				if (BridgeAudioManager.Instance != null)
				{
					BridgeAudioManager.Instance.Play("Invalid_Placement");
				}
				Debug.LogWarning("//-- [Selection] Cannot start bridge here: The position is obstructed.");
				return;
			}

			if (BridgeAudioManager.Instance != null)
			{
				BridgeAudioManager.Instance.Play("Start_Placement");
			}

			//-- Apply base height to start point
			position.y += _manager.Config.BaseHeight;
			_manager.SetStartPoint(position);
			_manager.ChangeToPlacingState();
		}

		public void HandleCancel()
		{
			if (BridgeAudioManager.Instance != null)
			{
				BridgeAudioManager.Instance.Play("Cancel_Placement");
			}
			_manager.CancelPlacement();
		}

		public void OnDrawGizmos() 
		{
			if (_preview == null || !_preview.gameObject.activeInHierarchy) return;

			Gizmos.color = _gizmoBlocked ? Color.red : Color.green;
			Gizmos.DrawWireSphere(_gizmoPos, _gizmoRadius);
		}
	}
}