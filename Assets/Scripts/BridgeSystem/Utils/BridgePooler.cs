//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using System.Collections.Generic;
using BridgeSystem.Core;
namespace BridgeSystem.Utils
{
	/// <summary>
	/// Optimized object pooling system for bridge parts.
	/// </summary>
	public sealed class BridgePooler : MonoBehaviour
	{
		public static BridgePooler Instance { get; private set; }
		public static bool IsInitialized { get; private set; }

		public event System.Action OnPoolsInitialized;

		[System.Serializable]
		public sealed class Pool
		{
			[Header("Pool Configuration")]
			public BridgePartType partType;
			public GameObject prefab;

			[Tooltip("Initial pool size.")]
			public int initialSize = 20;

			[Tooltip("Maximum pool size. 0 = unlimited.")]
			public int maxSize = 100;

			[Tooltip("How many objects to create when pool is exhausted.")]
			public int expansionSize = 5;

			[Header("Runtime Data (Read-only)")]
			[SerializeField] private int activeCount;
			[SerializeField] private int totalCreated;

			[HideInInspector] public Transform poolParent;
			public Queue<GameObject> availableObjects;

			public int ActiveCount => activeCount;
			public int TotalCreated => totalCreated;

			public void IncrementActive() => activeCount++;
			public void DecrementActive() => activeCount--;
			public void IncrementTotal() => totalCreated++;
		}

		[Header("Pool Settings")]
		[SerializeField] private List<Pool> pools = new();
		[SerializeField] private bool _showDebugInfo = true;

		private Dictionary<BridgePartType, Pool> _poolDictionary;

		#region Unity Lifecycle
		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				Debug.LogWarning($"BridgePooler: Multiple instances detected. Destroying '{gameObject.name}'");
				Destroy(gameObject);
				return;
			}
			Instance = this;
			
			Initialize();
		}
		#endregion

		#region Private API
		private GameObject CreatePooledObject(Pool pool)
		{
			GameObject obj = Instantiate(pool.prefab, pool.poolParent);
			obj.SetActive(false);
			pool.availableObjects.Enqueue(obj);
			pool.IncrementTotal();
			return obj;
		}

		private void ExpandPool(Pool pool)
		{
			if (pool.maxSize > 0 && pool.TotalCreated >= pool.maxSize) return;

			int expansionCount = pool.expansionSize;
			if (pool.maxSize > 0)
			{
				int remaining = pool.maxSize - pool.TotalCreated;
				expansionCount = Mathf.Min(expansionCount, remaining);
			}

			for (int i = 0; i < expansionCount; i++)
			{
				CreatePooledObject(pool);
			}
		}
		#endregion

		#region Public API
		public void Initialize()
		{
			if (IsInitialized) return;

			_poolDictionary = new Dictionary<BridgePartType, Pool>(pools.Count);

			foreach (Pool pool in pools)
			{
				if (pool.prefab == null) 
				{
					Debug.LogWarning($"[BridgePooler] Pool for {pool.partType} has no prefab assigned!");
					continue;
				}

				GameObject parentObj = new GameObject($"{pool.partType}Pool");
				parentObj.transform.SetParent(transform);
				pool.poolParent = parentObj.transform;

				pool.availableObjects = new Queue<GameObject>(pool.initialSize);

				for (int i = 0; i < pool.initialSize; i++)
				{
					CreatePooledObject(pool);
				}

				_poolDictionary.Add(pool.partType, pool);

				if (_showDebugInfo)
				{
					Debug.Log($"[BridgePooler] Initialized {pool.partType} pool with {pool.initialSize} objects");
				}
			}

			IsInitialized = true;
			OnPoolsInitialized?.Invoke();
		}

		public int GetPoolCount(BridgePartType type)
		{
			if (_poolDictionary == null || !_poolDictionary.TryGetValue(type, out Pool pool)) return 0;
			return pool.availableObjects.Count;
		}

		public GameObject Get(BridgePartType type)
		{
			if (!_poolDictionary.TryGetValue(type, out Pool pool)) return null;

			GameObject obj;
			if (pool.availableObjects.Count > 0)
			{
				obj = pool.availableObjects.Dequeue();
			}
			else
			{
				ExpandPool(pool);
				if (pool.availableObjects.Count > 0)
				{
					obj = pool.availableObjects.Dequeue();
				}
				else return null;
			}

			//-- Restore original prefab scale and rotation to avoid "random" changes
			obj.transform.localScale = pool.prefab.transform.localScale;
			obj.transform.localRotation = pool.prefab.transform.localRotation;

			obj.SetActive(true);
			pool.IncrementActive();
			return obj;
		}

		public void ReturnToPool(GameObject obj, BridgePartType type)
		{
			if (obj == null) return;
			if (!_poolDictionary.TryGetValue(type, out Pool pool))
			{
				Destroy(obj);
				return;
			}

			if (pool.maxSize > 0 && pool.availableObjects.Count >= pool.maxSize)
			{
				Destroy(obj);
				pool.DecrementActive();
				return;
			}

			obj.SetActive(false);
			obj.transform.SetParent(pool.poolParent);
			pool.availableObjects.Enqueue(obj);
			pool.DecrementActive();
		}
		#endregion
	}
}