//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using BridgeSystem.Utils;
namespace BridgeSystem.Core
{
	public sealed class PlacingState : IPlacementState
	{
		private readonly BridgeManager _manager;
		private BridgeInstance _activeBridge;
		private Vector3 _startPoint;
		private Vector3 _lastMovePosition;
		private const float MOVE_THRESHOLD = 0.5f;
		private const float MOVE_THRESHOLD_SQR = MOVE_THRESHOLD * MOVE_THRESHOLD;
		private const float MIN_CAST_DISTANCE = 0.1f;

		private bool _isMovingStartPoint;
		private Vector3 _clickOffset;

		//-- Cached physics values
		private int _bridgeLayerMask;
		private float _bridgeWidth;
		private float _collisionMultiplier;
		private Vector3 _verticalOffset;
		private readonly RaycastHit[] _raycastHits = new RaycastHit[1];
		private Camera _mainCamera;
		private LayerMask _floorLayer;

#if UNITY_EDITOR
		//-- Gizmo values
		private Vector3 _gizmoStart;
		private Vector3 _gizmoEnd;
		private float _gizmoRadius;
		private bool _gizmoBlocked;
#endif
		public PlacingState(BridgeManager manager, bool movingStart = false, Vector3 offset = default)
		{
			_manager = manager;
			_isMovingStartPoint = movingStart;
			_clickOffset = offset;
		}

		public void Enter()
		{
			_activeBridge = _manager.ActiveBridge;
			_startPoint = _manager.StartPoint;
			
			_lastMovePosition = _isMovingStartPoint ? _activeBridge.PointA : _activeBridge.PointB;

			_bridgeLayerMask = _manager.InputManager.BridgeLayer.value;
			_bridgeWidth = _manager.Config.BridgeWidth;
			_collisionMultiplier = _manager.Config.CollisionRadiusMultiplier;
			_verticalOffset = Vector3.up * _manager.Config.VerticalOffset;
			_floorLayer = _manager.InputManager.FloorLayer;
			_mainCamera = _manager.InputManager.MainCamera;

			if (_activeBridge != null)
			{
				_activeBridge.OnExpanded += HandleExpansion;
				_activeBridge.OnContracted += HandleContraction;

				//-- Reparent back to world root (null) when placement starts (unsure if i still need this)
				_activeBridge.transform.SetParent(null, true);
			}
		}

		public void Exit() 
		{
			if (_activeBridge != null)
			{
				_activeBridge.OnExpanded -= HandleExpansion;
				_activeBridge.OnContracted -= HandleContraction;
			}
		}

		public void HandlePointerMove(Vector2 screenPosition)
		{
			if (_activeBridge == null) return;
			if (_mainCamera == null) return;

			if (!BridgeRaycastHelper.TryGetFloorPosition(_mainCamera, screenPosition, _floorLayer, out Vector3 position))
			{
				return;
			}

			Vector3 targetPos = position + _clickOffset;
			targetPos.y = _startPoint.y;

			Vector3 diff = targetPos - _lastMovePosition;
			if (diff.sqrMagnitude < MOVE_THRESHOLD_SQR) return;
			
			//-- Check for obstructions using SphereCast
			Vector3 start = _startPoint + _verticalOffset;
			Vector3 end = targetPos + _verticalOffset;
			Vector3 direction = end - start;
			float sqrDist = direction.sqrMagnitude;
			float radius = _bridgeWidth * _collisionMultiplier;

			bool isBlocked = false;
			if (sqrDist > MIN_CAST_DISTANCE * MIN_CAST_DISTANCE)
			{
				float distance = Mathf.Sqrt(sqrDist);
				int hitCount = Physics.SphereCastNonAlloc(start, radius, direction.normalized, _raycastHits, distance, _bridgeLayerMask);
				isBlocked = hitCount > 0;
			}
			else
			{
				isBlocked = Physics.CheckSphere(start, radius, _bridgeLayerMask);
			}

			//-- Update gizmo debug data
			_gizmoStart = start;
			_gizmoEnd = end;
			_gizmoRadius = radius;
			_gizmoBlocked = isBlocked;

			_activeBridge.SetObstructed(isBlocked);

			//-- Correctly update either A or B without flipping the bridge
			Vector3 transformPosBefore = _activeBridge.transform.position;
			if (_isMovingStartPoint)
			{
				Debug.Log($"//-- [PlacingState] Editing START piece | targetPos: {targetPos} | _startPoint (anchor): {_startPoint} | transform.pos before: {transformPosBefore}");
				_activeBridge.UpdateBridge(targetPos, _startPoint, true);
				Debug.Log($"//-- [PlacingState] After UpdateBridge(anchorPointB=true): transform.position = {_activeBridge.transform.position} | Expected anchor at: {_startPoint}");
			}
			else
			{
				_activeBridge.UpdateBridge(_startPoint, targetPos, false);
			}

			_lastMovePosition = targetPos;
		}

		public void HandlePlacementClick(Vector3 position)
		{
			if (_activeBridge == null) return;

			if (_activeBridge.IsValidPlacement)
			{
				if (BridgeAudioManager.Instance != null)
				{
					BridgeAudioManager.Instance.Play("Final_Placement");
				}

				//-- Apply base height to the final position
				position.y += _manager.Config.BaseHeight;
				_manager.FinalizeBridge(position);
				_manager.ChangeState(new IdleState(_manager));
			}
			else
			{
				if (BridgeAudioManager.Instance != null)
				{
					BridgeAudioManager.Instance.Play("Invalid_Placement");
				}

				if (_activeBridge.IsObstructed)
				{
					Debug.LogWarning("//-- [Placement] Cannot place bridge: The path is obstructed by another bridge.");
				}
				else if (!_activeBridge.HasEndPiece || !_activeBridge.HasStartPiece || !_activeBridge.HasMiddlePiece)
				{
					Debug.LogWarning("//-- [Placement] Cannot place bridge: It's too short (missing Start, Middle, or End piece).");
				}
			}
		}

		public void HandleCancel()
		{
			if (BridgeAudioManager.Instance != null)
			{
				BridgeAudioManager.Instance.Play("Cancel_Placement");
			}
			_manager.CancelPlacement();
		}

		private void HandleExpansion()
		{
			if (BridgeAudioManager.Instance != null)
			{
				BridgeAudioManager.Instance.Play("Expand_Bridge");
			}
		}

		private void HandleContraction()
		{
			if (BridgeAudioManager.Instance != null)
			{
				BridgeAudioManager.Instance.Play("Contract_Bridge");
			}
		}

		public void OnDrawGizmos()
		{
			if (_activeBridge == null) return;

			Gizmos.color = _gizmoBlocked ? Color.red : Color.green;
			
			//-- Draw the path sweep
			Gizmos.DrawLine(_gizmoStart, _gizmoEnd);
			Gizmos.DrawWireSphere(_gizmoStart, _gizmoRadius);
			Gizmos.DrawWireSphere(_gizmoEnd, _gizmoRadius);
			
			//-- Draw a simple connecting volume
			Vector3 dir = (_gizmoEnd - _gizmoStart).normalized;
			if (dir != Vector3.zero)
			{
				Vector3 side = Vector3.Cross(dir, Vector3.up) * _gizmoRadius;
				Gizmos.DrawLine(_gizmoStart + side, _gizmoEnd + side);
				Gizmos.DrawLine(_gizmoStart - side, _gizmoEnd - side);
			}
		}
	}
}