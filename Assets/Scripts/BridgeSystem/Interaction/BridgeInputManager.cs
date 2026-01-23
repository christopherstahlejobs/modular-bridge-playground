//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using UnityEngine.InputSystem;
using System;
using BridgeSystem.Utils;
namespace BridgeSystem.Interaction
{
	/// <summary>
	/// Event-driven input manager using Input System.
	/// Handles the Selection -> Click A -> Drag -> Click B flow globally.
	/// </summary>
	public sealed class BridgeInputManager : MonoBehaviour
	{
		public event Action OnSelectBridgeToggle;
		public event Action OnCancel;
		public event Action<Vector3> OnPlacementClick;
		public event Action<Vector2> OnPointerMoved;

		[SerializeField] private InputActionReference _selectBridgeAction;
		[SerializeField] private InputActionReference _cancelPlacementAction;
		[SerializeField] private InputActionReference _pointerPositionAction;
		[SerializeField] private InputActionReference _placementClickAction;
		private Camera _mainCamera;
		[SerializeField] private LayerMask _floorLayer;
		[SerializeField] private LayerMask _bridgeLayer;

		private Vector2 _currentMousePos;
		private bool _cachedHitSuccess;
		private Vector3 _cachedFloorPos;

		public LayerMask FloorLayer => _floorLayer;
		public LayerMask BridgeLayer => _bridgeLayer;
		public Camera MainCamera => _mainCamera;
		
		#region Unity Lifecycle
		private void Awake()
		{
			_mainCamera = Camera.main;
		}

		private void OnEnable()
		{
			if (_selectBridgeAction != null)
			{
				_selectBridgeAction.action.Enable();
				_selectBridgeAction.action.performed += OnSelectBridgePerformed;
			}

			if (_cancelPlacementAction != null)
			{
				_cancelPlacementAction.action.Enable();
				_cancelPlacementAction.action.performed += OnCancelPerformed;
			}

			if (_pointerPositionAction != null)
			{
				_pointerPositionAction.action.Enable();
				_pointerPositionAction.action.performed += OnPointerPositionPerformed;
				_currentMousePos = _pointerPositionAction.action.ReadValue<Vector2>();
			}

			if (_placementClickAction != null)
			{
				_placementClickAction.action.Enable();
				_placementClickAction.action.performed += OnPlacementClickPerformed;
			}
		}

		private void OnDisable()
		{
			if (_selectBridgeAction != null)
			{
				_selectBridgeAction.action.performed -= OnSelectBridgePerformed;
				_selectBridgeAction.action.Disable();
			}

			if (_cancelPlacementAction != null)
			{
				_cancelPlacementAction.action.performed -= OnCancelPerformed;
				_cancelPlacementAction.action.Disable();
			}

			if (_pointerPositionAction != null)
			{
				_pointerPositionAction.action.performed -= OnPointerPositionPerformed;
				_pointerPositionAction.action.Disable();
			}

			if (_placementClickAction != null)
			{
				_placementClickAction.action.performed -= OnPlacementClickPerformed;
				_placementClickAction.action.Disable();
			}
		}
		#endregion

		#region Private API
		private void OnSelectBridgePerformed(InputAction.CallbackContext context) => OnSelectBridgeToggle?.Invoke();
		
		private void OnCancelPerformed(InputAction.CallbackContext context) => OnCancel?.Invoke();

		private void OnPointerPositionPerformed(InputAction.CallbackContext context)
		{
			_currentMousePos = context.ReadValue<Vector2>();
			
			OnPointerMoved?.Invoke(_currentMousePos);
		}

		private void OnPlacementClickPerformed(InputAction.CallbackContext context)
		{
			if (TryGetMouseFloorPosition(out Vector3 floorPos))
				OnPlacementClick?.Invoke(floorPos);
		}

		private void PerformRaycast()
		{
			_cachedHitSuccess = BridgeRaycastHelper.TryGetFloorPosition(_mainCamera, _currentMousePos, _floorLayer, out _cachedFloorPos);
		}
		#endregion

		#region Public API
		public bool TryGetMouseFloorPosition(out Vector3 pos)
		{
			PerformRaycast();

			pos = _cachedFloorPos;
			return _cachedHitSuccess;
		}
		#endregion
	}
}