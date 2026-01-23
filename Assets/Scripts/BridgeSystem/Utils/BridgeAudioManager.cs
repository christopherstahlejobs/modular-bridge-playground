//-- � 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using System.Collections.Generic;
using BridgeSystem.Core;
using System.Collections;
namespace BridgeSystem.Utils
{
	/// <summary>
	/// Pooled audio manager for playing sfx
	/// </summary>
	public sealed class BridgeAudioManager : MonoBehaviour
	{
		public static BridgeAudioManager Instance { get; private set; }

		[System.Serializable]
		private struct AudioEntry
		{
			public string name;
			public AudioClip clip;
			public float cooldown; 
		}

		[Header("SFX Entries")]
		[SerializeField] private List<AudioEntry> _entries = new();
		[SerializeField] private bool _showDebugInfo = true;

		private Dictionary<string, AudioClip> _clipCache;
		private Dictionary<string, float> _cooldownCache;
		private Dictionary<string, float> _lastPlayTimes;
		private readonly Dictionary<float, WaitForSeconds> _waitCache = new();
		private readonly Dictionary<GameObject, AudioSource> _sourceCache = new();

		#region Unity Lifecycle
		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				Destroy(gameObject);
				return;
			}
			Instance = this;

			//-- Initialize caches with capacity
			int entryCount = _entries.Count;
			_clipCache = new Dictionary<string, AudioClip>(entryCount);
			_cooldownCache = new Dictionary<string, float>(entryCount);
			_lastPlayTimes = new Dictionary<string, float>(entryCount);

			foreach (var entry in _entries)
			{
				if (!string.IsNullOrEmpty(entry.name))
				{
					_clipCache[entry.name] = entry.clip;
					_cooldownCache[entry.name] = entry.cooldown > 0 ? entry.cooldown : 0.1f;
					_lastPlayTimes[entry.name] = -999f;
				}
			}
		}

		private void Start()
		{
			if (BridgePooler.IsInitialized)
			{
				WarmSourceCache();
			}
			else
			{
				BridgePooler.Instance.OnPoolsInitialized += HandlePoolsInitialized;
			}
		}

		private void OnDestroy()
		{
			if (BridgePooler.Instance != null)
			{
				BridgePooler.Instance.OnPoolsInitialized -= HandlePoolsInitialized;
			}
		}
		#endregion
		
		#region Private API
		private void HandlePoolsInitialized()
		{
			BridgePooler.Instance.OnPoolsInitialized -= HandlePoolsInitialized;
			WarmSourceCache();
		}

		private void WarmSourceCache()
		{
			//-- Pull all sources from the pool to pre-cache their components
			int poolCount = BridgePooler.Instance.GetPoolCount(BridgePartType.SFX_Source);
			if (poolCount <= 0) return;

			List<GameObject> tempBatch = new List<GameObject>(poolCount);
			
			for (int i = 0; i < poolCount; i++)
			{
				GameObject obj = BridgePooler.Instance.Get(BridgePartType.SFX_Source);
				if (obj == null) break;

				tempBatch.Add(obj);
				
				if (!_sourceCache.ContainsKey(obj))
				{
					var source = obj.GetComponent<AudioSource>();
					_sourceCache.Add(obj, source);
				}
			}

			//-- Return them all to the pool after cached
			foreach (var obj in tempBatch)
			{
				BridgePooler.Instance.ReturnToPool(obj, BridgePartType.SFX_Source);
			}

			if(_showDebugInfo) Debug.Log($"//-- [Audio] Cache Warming Complete: {_sourceCache.Count} sources ready.");
		}

		private System.Collections.IEnumerator ReturnToPoolRoutine(GameObject obj, float delaySeconds)
		{
			if (!_waitCache.TryGetValue(delaySeconds, out var wait))
			{
				wait = new WaitForSeconds(delaySeconds);
				_waitCache[delaySeconds] = wait;
			}
			yield return wait;

			if (obj != null && BridgePooler.Instance != null && Application.isPlaying)
			{
				BridgePooler.Instance.ReturnToPool(obj, BridgePartType.SFX_Source);
			}
		}
		#endregion

		#region Public API
		/// <summary>
		/// Plays a sound clip using a pooled audio source.
		/// </summary>
		public void Play(string soundName)
		{
			if (string.IsNullOrEmpty(soundName)) return;

			if (!_clipCache.TryGetValue(soundName, out var clip) || clip == null)
			{
				Debug.LogWarning($"//-- [Audio] Sound '{soundName}' not found or clip is null.");
				return;
			}

			//-- 1. Safety Check: Cooldown
			float currentTime = Time.time;
			if (currentTime - _lastPlayTimes[soundName] < _cooldownCache[soundName])
			{
				return;
			}

			//-- 2. Get Pooled Source
			GameObject pooledObj = BridgePooler.Instance.Get(BridgePartType.SFX_Source);
			if (pooledObj == null)
			{
				Debug.LogWarning("//-- [Audio] Failed to get pooled SFX_Source.");
				return;
			}

			//-- 3. Configure and Play
			if (!_sourceCache.TryGetValue(pooledObj, out AudioSource source))
			{
				Debug.LogWarning($"//-- [Audio] Cache Miss: Runtime GetComponent for {pooledObj.name} (Pool Expansion)");
				
				//-- Handle pool expansion: cache new objects as they appear during runtime
				source = pooledObj.GetComponent<AudioSource>();
				_sourceCache.Add(pooledObj, source);
			}

			source.clip = clip;
			source.Play();

			//-- 4. Record Play Time
			_lastPlayTimes[soundName] = currentTime;

			//-- 5. Return to pool after finished
			StartCoroutine(ReturnToPoolRoutine(pooledObj, clip.length));
		}
		#endregion
	}
}