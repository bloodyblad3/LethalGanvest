using System;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GanvestCompany
{
    /// <summary>
    /// Small summoned Pepe minion. Server owns navigation, attacks, health and
    /// lifetime; NetworkTransform replicates its movement to every client.
    /// </summary>
    public sealed class GanvestPepeAI : NetworkBehaviour, IHittable
    {
        private const int MaxHealth = 3;
        private const float AttackCooldown = 2f;
        private const float AttackRange = 1.65f;
        private const float MoveSpeed = 4.5f;
        private const float Lifetime = 22f;

        private static int _activeCount;
        private static int _reservedCount;

        private NavMeshAgent? _agent;
        private AudioSource? _audioSource;
        private Transform? _visualRoot;
        private Vector3 _visualBasePosition;
        private float _expiresAt;
        private float _nextThinkAt;
        private float _nextAttackAt;
        private float _nextCommanderCheckAt;
        private ulong _commanderNetworkObjectId;
        private int _health = MaxHealth;
        private Vector3 _visualBaseScale = Vector3.one;
        private float _restoreScaleAt;
        private bool _despawning;
        private PlayerControllerB? _target;

        public static int ActiveCount => _activeCount;
        public static int ActiveOrReservedCount => _activeCount + _reservedCount;

        public void SetCommanderNetworkObjectId(ulong networkObjectId)
        {
            // Called by the server on the instantiated prefab before Spawn().
            if (!IsSpawned)
                _commanderNetworkObjectId = networkObjectId;
        }

        public static int ReserveSpawnSlots(int requested, int maximum)
        {
            int free = Mathf.Max(0, maximum - ActiveOrReservedCount);
            int reserved = Mathf.Clamp(requested, 0, free);
            _reservedCount += reserved;
            return reserved;
        }

        public static void ReleaseSpawnReservation()
        {
            _reservedCount = Mathf.Max(0, _reservedCount - 1);
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
            ConfigureAudioSource();

            _visualRoot = transform.Find("VisualRoot");
            if (_visualRoot != null)
            {
                _visualBasePosition = _visualRoot.localPosition;
                _visualBaseScale = _visualRoot.localScale;
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            // OnNetworkSpawn runs on every peer, so the spawn squeak is local
            // on every client without sending duplicate audio RPCs.
            PlayPepeSound(PepeAudio.SpawnClip, 0.9f);

            if (!IsServer)
                return;

            _activeCount++;
            ReleaseSpawnReservation();
            _health = MaxHealth;
            GanvestLog.Info($"A little Pepe joined the hunt. Active minions: {_activeCount}/3.");
            _expiresAt = Time.time + Lifetime;
            _nextThinkAt = Time.time + 0.1f;
            _nextAttackAt = Time.time + UnityEngine.Random.Range(0.65f, 1.55f);
            _nextCommanderCheckAt = Time.time + 0.5f;

            if (_agent != null)
            {
                _agent.speed = MoveSpeed;
                _agent.acceleration = 18f;
                _agent.angularSpeed = 720f;
                _agent.stoppingDistance = 0.85f;
                _agent.isStopped = false;
            }

            GanvestLog.Info("A little Pepe joined the hunt.");
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                _activeCount = Mathf.Max(0, _activeCount - 1);
                GanvestLog.Info($"A Pepe left the hunt. Active minions: {_activeCount}/3.");
            }
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            AnimateHop();

            if (!IsServer || !IsSpawned || _despawning)
                return;

            if (Time.time >= _expiresAt)
            {
                Despawn();
                return;
            }

            if (Time.time >= _nextCommanderCheckAt)
            {
                _nextCommanderCheckAt = Time.time + 0.5f;
                if (!IsCommanderAlive())
                {
                    Despawn();
                    return;
                }
            }

            if (Time.time >= _nextThinkAt)
            {
                _nextThinkAt = Time.time + 0.22f;
                FindTarget();
                UpdatePath();
            }

            if (_target != null && !_target.isPlayerDead)
            {
                float distance = Vector3.Distance(transform.position, _target.transform.position);
                if (distance <= AttackRange && Time.time >= _nextAttackAt && HasClearAttackPath(_target))
                {
                    _nextAttackAt = Time.time + AttackCooldown;
                    int attackDamage = Mathf.Clamp(
                        GanvestPlugin.PepeAttackDamage != null ? GanvestPlugin.PepeAttackDamage.Value : 12,
                        1,
                        50);
                    _target.DamagePlayer(attackDamage);
                    AttackFeedbackClientRpc();
                    GanvestLog.Info("Pepe bit a player.");
                }
            }
        }

        private bool IsCommanderAlive()
        {
            if (_commanderNetworkObjectId == 0 || NetworkManager.Singleton == null || NetworkManager.Singleton.SpawnManager == null)
                return false;

            if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(_commanderNetworkObjectId, out NetworkObject commanderObject))
                return false;

            GanvestEnemyAI commander = commanderObject.GetComponent<GanvestEnemyAI>();
            return commander != null && !commander.IsDeadForPepe;
        }

        private void FindTarget()
        {
            _target = null;
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null)
                return;

            float nearestDistance = float.MaxValue;
            foreach (PlayerControllerB player in round.allPlayerScripts)
            {
                if (player == null || player.isPlayerDead)
                    continue;

                float distance = (player.transform.position - transform.position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    _target = player;
                }
            }
        }


        private bool HasClearAttackPath(PlayerControllerB player)
        {
            Vector3 origin = transform.position + Vector3.up * 0.34f;
            Vector3 destination = player.transform.position + Vector3.up * 0.72f;
            Vector3 direction = destination - origin;
            float distance = direction.magnitude;
            if (distance <= 0.01f)
                return true;

            int mask = Physics.DefaultRaycastLayers;
            int enemyLayer = LayerMask.NameToLayer("Enemies");
            if (enemyLayer >= 0)
                mask &= ~(1 << enemyLayer);

            if (Physics.Raycast(origin, direction.normalized, out RaycastHit hit, distance, mask, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<PlayerControllerB>() == player;

            return true;
        }

        private void UpdatePath()
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
                return;

            if (_target == null)
            {
                _agent.ResetPath();
                return;
            }

            _agent.isStopped = false;
            _agent.SetDestination(_target.transform.position);
        }

        private void AnimateHop()
        {
            if (_visualRoot == null)
                return;

            // Keep the Pepe visibly hopping on remote clients too; their local
            // target reference is intentionally not authoritative.
            float hop = Mathf.Abs(Mathf.Sin(Time.time * 10f)) * 0.075f;
            _visualRoot.localPosition = _visualBasePosition + Vector3.up * hop;
            _visualRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f) * 4f, 0f);
            if (_restoreScaleAt > 0f && Time.time >= _restoreScaleAt)
            {
                _visualRoot.localScale = _visualBaseScale;
                _restoreScaleAt = 0f;
            }
        }

        bool IHittable.Hit(int force, Vector3 hitDirection, PlayerControllerB playerWhoHit, bool playHitSFX, int hitID)
        {
            if (!IsSpawned || _despawning)
                return false;

            // The server accepts one health point per validated shovel contact.
            // Never trust a client-provided force value for authoritative health.
            if (IsServer)
            {
                if (!IsValidPlayerHit(playerWhoHit))
                    return false;

                ApplyHitOnServer();
            }
            else
            {
                ApplyHitServerRpc();
            }

            return true;
        }

        [ServerRpc(RequireOwnership = false)]
        private void ApplyHitServerRpc(ServerRpcParams rpcParams = default)
        {
            if (!IsServer || !IsSpawned || _despawning ||
                !IsValidRemotePlayerHit(rpcParams.Receive.SenderClientId))
            {
                return;
            }

            ApplyHitOnServer();
        }

        private bool IsValidRemotePlayerHit(ulong senderClientId)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null)
                return false;

            foreach (PlayerControllerB player in round.allPlayerScripts)
            {
                if (player == null || player.isPlayerDead || player.actualClientId != senderClientId)
                    continue;

                return IsValidPlayerHit(player);
            }

            return false;
        }

        private bool IsValidPlayerHit(PlayerControllerB player)
        {
            if (player == null || player.isPlayerDead)
                return false;

            const float maximumHitDistance = 6f;
            return (player.transform.position - transform.position).sqrMagnitude <=
                maximumHitDistance * maximumHitDistance;
        }

        private void ApplyHitOnServer()
        {
            if (!IsServer || !IsSpawned || _despawning)
                return;

            _health--;
            if (_health <= 0)
            {
                GanvestLog.Info("A Pepe was defeated by the player.");
                Despawn();
                return;
            }

            GanvestLog.Info($"Pepe hit; health remaining: {_health}/{MaxHealth}.");
            HitFeedbackClientRpc();
        }

        [ClientRpc]
        private void HitFeedbackClientRpc()
        {
            PlayPepeSound(PepeAudio.HitClip, 0.85f);
            if (_visualRoot != null)
            {
                _visualRoot.localScale = _visualBaseScale * 0.90f;
                _restoreScaleAt = Time.time + 0.12f;
            }
        }

        [ClientRpc]
        private void AttackFeedbackClientRpc()
        {
            PlayPepeSound(PepeAudio.BiteClip, 1f);
            if (_visualRoot != null)
            {
                _visualRoot.localScale = _visualBaseScale * 1.08f;
                _restoreScaleAt = Time.time + 0.12f;
            }
        }

        private void ConfigureAudioSource()
        {
            if (_audioSource == null)
                return;

            _audioSource.enabled = true;
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.mute = false;
            _audioSource.volume = 1f;
            _audioSource.pitch = 1f;
            _audioSource.priority = 64;
            _audioSource.dopplerLevel = 0f;
            _audioSource.spatialBlend = 1f;
            _audioSource.rolloffMode = AudioRolloffMode.Linear;
            _audioSource.minDistance = 2f;
            _audioSource.maxDistance = 36f;
            _audioSource.spread = 20f;
        }

        private void PlayPepeSound(AudioClip clip, float volumeScale)
        {
            if (clip == null)
                return;

            // Reacquire the emitter if another component removed it after Awake.
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
                if (_audioSource == null)
                    _audioSource = gameObject.AddComponent<AudioSource>();
                ConfigureAudioSource();
            }

            if (_audioSource == null)
                return;

            float configuredVolume = GanvestPlugin.PepeSoundVolume != null
                ? Mathf.Clamp01(GanvestPlugin.PepeSoundVolume.Value)
                : 0.75f;

            _audioSource.PlayOneShot(clip, configuredVolume * Mathf.Clamp01(volumeScale));
        }

        private void Despawn()
        {
            if (_despawning)
                return;

            _despawning = true;
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.isStopped = true;

            if (NetworkObject != null && NetworkObject.IsSpawned)
                NetworkObject.Despawn(true);
            else
                Destroy(gameObject);
        }
    }
}
