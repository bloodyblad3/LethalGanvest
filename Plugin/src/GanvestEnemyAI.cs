using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GanvestCompany
{
    /// <summary>
    /// Server-owned Ganvest AI. The prefab Behaviour States remain ordered:
    /// 0 Wandering, 1 Hunting, 2 Dancing. Observation and summoning are timed
    /// sub-phases so the existing EnemyAI prefab contract does not change.
    /// </summary>
    public sealed class GanvestEnemyAI : EnemyAI
    {
        private enum Mood
        {
            Wandering = 0,
            Hunting = 1,
            Dancing = 2
        }

        private enum AnimationState
        {
            Walk = 0,
            Run = 1,
            Observe = 2,
            Summon = 3,
            Talk = 4,
            Stun = 5,
            Dance = 6,
            Idle = 7,
            KillEnemy = 8
        }

        // Lower 4 bits carry the Animator state; upper bits distinguish repeated
        // requests for the same state so the same trigger can be played again.
        private const int AnimationStateMask = 0x0F;
        private const int AnimationRevisionShift = 4;

        private static readonly int TriggerKillEnemy = Animator.StringToHash("KillEnemy");
        private static readonly int TriggerStun = Animator.StringToHash("Stun");
        private static readonly int TriggerObserve = Animator.StringToHash("Observe");
        private static readonly int TriggerSummon = Animator.StringToHash("Summon");
        private static readonly int TriggerTalk = Animator.StringToHash("Talk");
        private static readonly int TriggerDance = Animator.StringToHash("Dance");
        private static readonly int TriggerRun = Animator.StringToHash("Run");
        private static readonly int TriggerWalk = Animator.StringToHash("Walk");
        private static readonly int TriggerIdle = Animator.StringToHash("Idle");
        private static readonly int[] AnimationTriggerHashes =
        {
            TriggerKillEnemy, TriggerStun, TriggerObserve, TriggerSummon,
            TriggerTalk, TriggerDance, TriggerRun, TriggerWalk, TriggerIdle
        };

        private readonly NetworkVariable<int> _animationState = new NetworkVariable<int>(
            -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private const float PlayerSenseRange = 48f;
        private const float MaxHuntDistance = 82f;
        private const float DanceMinDuration = 2.8f;
        private const float DanceMaxDuration = 5.2f;
        private const float ObserveMinDuration = 1.7f;
        private const float ObserveMaxDuration = 2.8f;
        private const float SummonWindup = 1.25f;
        private const int NormalSummonCount = 2;
        private const int SpecialSummonCount = 3;
        private const float StunRange = 2.35f;
        private const float JumpscareCheckMinInterval = 25f;
        private const float JumpscareCheckMaxInterval = 35f;
        private const float JumpscareRange = 10f;
        private const double JumpscareChance = 0.25;

        private const int VoiceFa = 0;
        private const int VoicePepe = 1;
        private const int VoiceShene = 2;
        private const int VoiceWatafa = 3;
        private const int VoiceTongueTwister = 4;

        private static readonly Dictionary<ulong, float> StunCooldowns = new Dictionary<ulong, float>();
        private static readonly Dictionary<ulong, float> JumpscareCooldowns = new Dictionary<ulong, float>();
        private System.Random _random = new System.Random(1);
        private System.Random _jumpscareRandom = new System.Random();
        private AudioSource? _voiceSource;
        private float _nextMoodCheck;
        private float _nextVoiceAt;
        private float _huntEndsAt;
        private float _danceEndsAt;
        private float _observeEndsAt;
        private float _nextSummonAt;
        private float _summonEndsAt;
        private float _nextStunCheckAt;
        private float _stunAnimationEndsAt;
        private float _talkAnimationEndsAt;
        private float _nextJumpscareCheckAt;
        private ulong _observedPlayerId;
        private bool _isObserving;
        private bool _isSummoning;
        private bool _specialSummonPending;
        private int _pendingSummonCount;
        private bool _deathAudioHandled;
        private int _shovelHitsRemaining = 4;
        private bool _reportedMissingPepePrefab;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _animationState.OnValueChanged += OnAnimationStateChanged;

            if (IsServer && IsOwner && _animationState.Value < 0)
                SetAnimationState(AnimationState.Walk);
            else if (_animationState.Value >= 0)
                ApplyAnimationTrigger(_animationState.Value & AnimationStateMask);
        }

        public override void OnNetworkDespawn()
        {
            _animationState.OnValueChanged -= OnAnimationStateChanged;
            base.OnNetworkDespawn();
        }

        private void OnAnimationStateChanged(int previousState, int newState)
        {
            ApplyAnimationTrigger(newState & AnimationStateMask);
        }

        private void SetAnimationState(AnimationState state)
        {
            if (!IsSpawned || !IsServer || !IsOwner)
                return;

            int revision = _animationState.Value < 0
                ? 0
                : _animationState.Value >> AnimationRevisionShift;
            if (revision >= 0x07FFFFFF)
                revision = 0;

            // Always advance the revision, even when the enum value is unchanged.
            // This makes consecutive Talk / Walk / Run requests observable by clients.
            _animationState.Value =
                ((revision + 1) << AnimationRevisionShift) | ((int)state & AnimationStateMask);
        }

        public override void Start()
        {
            base.Start();

            // Apply the replicated state after EnemyAI.Start has initialized creatureAnimator.
            if (_animationState.Value >= 0)
                ApplyAnimationTrigger(_animationState.Value & AnimationStateMask);

            // Use an independent contact counter: base EnemyAI hit handling is
            // called with zero force below so each shovel contact counts once.
            _shovelHitsRemaining = 4;
            enemyHP = _shovelHitsRemaining;
            PluginLog("Ganvest health initialized: 4 shovel hits.");

            int mapSeed = StartOfRound.Instance != null ? StartOfRound.Instance.randomMapSeed : 1;
            int instanceSeed = unchecked((mapSeed * 397) ^ thisEnemyIndex ^ Guid.NewGuid().GetHashCode() ^ Environment.TickCount ^ Time.frameCount);
            _random = new System.Random(instanceSeed);
            int jumpscareSeed = unchecked((mapSeed * 911) ^ (thisEnemyIndex * 131) ^ Guid.NewGuid().GetHashCode() ^ Time.frameCount);
            _jumpscareRandom = new System.Random(jumpscareSeed);
            _nextJumpscareCheckAt = Time.time + NextJumpscareCheckInterval();
            PluginLog($"Ganvest random stream initialized for instance {thisEnemyIndex}.");

            _voiceSource = creatureVoice != null ? creatureVoice : GetComponent<AudioSource>();
            if (_voiceSource == null)
                _voiceSource = gameObject.AddComponent<AudioSource>();

            ConfigureVoiceSource(_voiceSource);
            _nextMoodCheck = Time.time + RandomSeconds(3f, 6f);
            _nextVoiceAt = Time.time + RandomSeconds(3f, 7f);

            if (IsServer && IsOwner)
            {
                currentBehaviourStateIndex = (int)Mood.Wandering;
                if (agent != null)
                    agent.speed = ConfigValue(GanvestPlugin.WalkSpeed, 2.6f);
                StartSearch(transform.position);
                SetAnimationState(AnimationState.Walk);
            }

            PluginLog("Ganvest has entered the facility. Version 0.3.1 behaviour online.");
        }

        // These timers only drive one-shot animation returns; no direct damage is dealt.
        public override void Update()
        {
            base.Update();

            if (isEnemyDead)
            {
                if (!_deathAudioHandled)
                {
                    _deathAudioHandled = true;
                    if (_voiceSource != null)
                    {
                        _voiceSource.Stop();
                        if (dieSFX != null)
                            _voiceSource.PlayOneShot(dieSFX, Mathf.Clamp01(ConfigValue(GanvestPlugin.VoiceVolume, 0.95f)));
                    }
                }
                return;
            }

            if (!IsServer || !IsOwner || stunNormalizedTimer > 0f)
                return;

            if (_stunAnimationEndsAt > 0f && Time.time >= _stunAnimationEndsAt)
            {
                _stunAnimationEndsAt = 0f;
                if (currentBehaviourStateIndex == (int)Mood.Hunting && !_isSummoning)
                    SetAnimationState(AnimationState.Run);
            }

            if (_talkAnimationEndsAt > 0f && Time.time >= _talkAnimationEndsAt)
            {
                _talkAnimationEndsAt = 0f;
                if (_isSummoning || _isObserving || Time.time < _stunAnimationEndsAt)
                    return;
                SetAnimationState(currentBehaviourStateIndex == (int)Mood.Hunting
                    ? AnimationState.Run
                    : currentBehaviourStateIndex == (int)Mood.Dancing ? AnimationState.Dance : AnimationState.Walk);
            }

            // Keep the pursuit noisy, but never let casual chatter interrupt the
            // readable Observe/Summon/Stun actions.
            if (!_isSummoning && !_isObserving && Time.time >= _stunAnimationEndsAt && Time.time >= _nextVoiceAt)
            {
                bool hunting = currentBehaviourStateIndex == (int)Mood.Hunting;
                bool dancing = currentBehaviourStateIndex == (int)Mood.Dancing;
                PlayScheduledVoice();
                _nextVoiceAt = Time.time + (hunting
                    ? RandomSeconds(2.2f, 4.0f)
                    : dancing ? RandomSeconds(1.5f, 3.0f) : RandomSeconds(6f, 11f));
            }
        }

        public override void DoAIInterval()
        {
            base.DoAIInterval();

            if (isEnemyDead || !IsServer || !IsOwner || StartOfRound.Instance == null || StartOfRound.Instance.allPlayersDead)
                return;

            TickJumpscareScheduler();

            if (_isObserving)
            {
                TickObserving();
                return;
            }

            switch ((Mood)currentBehaviourStateIndex)
            {
                case Mood.Wandering:
                    TickWandering();
                    break;
                case Mood.Hunting:
                    TickHunting();
                    break;
                case Mood.Dancing:
                    TickDancing();
                    break;
                default:
                    SwitchToWandering();
                    break;
            }
        }

        private void TickJumpscareScheduler()
        {
            if (!IsServer || !IsOwner || !IsSpawned || isEnemyDead)
                return;

            if (Time.time < _nextJumpscareCheckAt)
                return;

            _nextJumpscareCheckAt = Time.time + NextJumpscareCheckInterval();

            if (GanvestPlugin.EnableJumpscare == null || !GanvestPlugin.EnableJumpscare.Value)
                return;

            PlayerControllerB? target = SelectNearbyJumpscareTarget();
            if (target == null || _jumpscareRandom.NextDouble() >= JumpscareChance)
                return;

            ulong clientId = target.playerClientId;
            float cooldown = Mathf.Clamp(ConfigValue(GanvestPlugin.JumpscareCooldown, 90f), 30f, 300f);
            JumpscareCooldowns[clientId] = Time.time + cooldown;

            JumpscareClientRpc(clientId, new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            });
        }

        private PlayerControllerB? SelectNearbyJumpscareTarget()
        {
            StartOfRound? round = StartOfRound.Instance;
            if (round == null || round.allPlayersDead || round.allPlayerScripts == null)
                return null;

            List<PlayerControllerB> candidates = new List<PlayerControllerB>();
            float maximumDistanceSquared = JumpscareRange * JumpscareRange;

            foreach (PlayerControllerB player in round.allPlayerScripts)
            {
                if (!IsValidTarget(player))
                    continue;

                if (JumpscareCooldowns.TryGetValue(player.playerClientId, out float readyAt) && Time.time < readyAt)
                    continue;

                if ((player.transform.position - transform.position).sqrMagnitude > maximumDistanceSquared)
                    continue;

                candidates.Add(player);
            }

            if (candidates.Count == 0)
                return null;

            return candidates[_jumpscareRandom.Next(candidates.Count)];
        }

        private void TickWandering()
        {
            if (agent != null)
                agent.speed = ConfigValue(GanvestPlugin.WalkSpeed, 2.6f);

            if (Time.time < _nextMoodCheck)
                return;

            TargetClosestPlayer(bufferDistance: 1.5f, requireLineOfSight: false);
            bool playerNearby = IsValidTarget(targetPlayer) &&
                Vector3.Distance(transform.position, targetPlayer!.transform.position) <= PlayerSenseRange;

            _nextMoodCheck = Time.time + RandomSeconds(3.5f, 5.5f);
            float aggressionChance = Mathf.Clamp01(ConfigValue(GanvestPlugin.AggressionChance, 0.68f));
            float danceChance = Mathf.Clamp01(ConfigValue(GanvestPlugin.DanceChance, 0.10f));

            if (playerNearby && _random.NextDouble() < aggressionChance)
            {
                BeginObserve(targetPlayer!);
                return;
            }

            if (!playerNearby && _random.NextDouble() < danceChance)
                BeginDance();
        }

        private void BeginObserve(PlayerControllerB player)
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            if (currentSearch != null)
                StopSearch(currentSearch);

            _isObserving = true;
            _observedPlayerId = player.playerClientId;
            _observeEndsAt = Time.time + RandomSeconds(ObserveMinDuration, ObserveMaxDuration);

            if (agent != null)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            FaceTarget(player.transform.position);
            SetAnimationState(AnimationState.Observe);
            PlayVoiceClientRpc(VoiceShene);
            PluginLog("Mood changed: OBSERVING.");
        }

        private void TickObserving()
        {
            TargetClosestPlayer(bufferDistance: 1.5f, requireLineOfSight: false);
            if (!IsValidTarget(targetPlayer) || targetPlayer!.playerClientId != _observedPlayerId ||
                Vector3.Distance(transform.position, targetPlayer.transform.position) > PlayerSenseRange)
            {
                _isObserving = false;
                if (agent != null)
                    agent.isStopped = false;
                SwitchToWandering();
                return;
            }

            FaceTarget(targetPlayer.transform.position);
            if (Time.time < _observeEndsAt)
                return;

            _isObserving = false;
            if (agent != null)
                agent.isStopped = false;
            BeginHunt();
        }

        private void TickHunting()
        {
            if (agent != null)
                agent.speed = ConfigValue(GanvestPlugin.RunSpeed, 5.5f);

            TargetClosestPlayer(bufferDistance: 1.5f, requireLineOfSight: false);
            if (!IsValidTarget(targetPlayer))
            {
                SwitchToWandering();
                return;
            }

            PlayerControllerB target = targetPlayer!;
            float distance = Vector3.Distance(transform.position, target.transform.position);
            if (distance > MaxHuntDistance)
            {
                PlayEscapeWhisper(target);
                SwitchToWandering();
                return;
            }

            if (Time.time >= _huntEndsAt)
            {
                // If the target managed to create real distance before the
                // hunt timer expired, let the escaped player hear the whisper.
                if (distance > PlayerSenseRange * 0.60f)
                    PlayEscapeWhisper(target);
                SwitchToWandering();
                return;
            }

            if (_isSummoning)
            {
                if (Time.time < _summonEndsAt)
                    return;

                _isSummoning = false;
                if (agent != null)
                    agent.isStopped = false;

                SpawnPepeGroup(_pendingSummonCount);
                SetAnimationState(AnimationState.Run);
                PluginLog(_specialSummonPending ? "Special Pepe summon completed." : "Pepe summon completed.");
                _specialSummonPending = false;
                _pendingSummonCount = 0;
            }

            if (distance <= StunRange && Time.time >= _nextStunCheckAt)
                TryStunPlayer(target);

            if (!_isSummoning && Time.time >= _nextSummonAt)
            {
                BeginSummon();
                if (_isSummoning)
                    return;
            }

            if (agent != null && !agent.isStopped)
                SetDestinationToPosition(target.transform.position);
        }

        private void BeginHunt()
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            if (currentSearch != null)
                StopSearch(currentSearch);

            if (agent != null)
                agent.isStopped = false;

            _huntEndsAt = Time.time + RandomSeconds(18f, 26f);
            if (_nextSummonAt <= Time.time)
                _nextSummonAt = Time.time + RandomSeconds(5f, 8f);
            _nextStunCheckAt = Time.time + 1f;
            SwitchToBehaviourClientRpc((int)Mood.Hunting);
            SetAnimationState(AnimationState.Run);
            PlayVoiceClientRpc(VoiceFa);
            PluginLog("Mood changed: HUNTING.");
        }

        private void BeginSummon()
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            if (Time.time < _stunAnimationEndsAt)
                return;

            int freeSlots = ConfiguredPepeLimit() - GanvestPepeAI.ActiveOrReservedCount;
            if (GanvestPlugin.PepePrefab == null)
            {
                if (!_reportedMissingPepePrefab)
                {
                    _reportedMissingPepePrefab = true;
                    PluginLog("Pepe prefab runtime reference is null at summon time. Check the active Ganvest DLL path and plugin lifecycle diagnostics; this is not a NavMesh failure.");
                }
                _nextSummonAt = Time.time + 8f;
                return;
            }

            if (freeSlots <= 0)
            {
                _nextSummonAt = Time.time + 4f;
                return;
            }

            int specialChancePercent = Mathf.Clamp(ConfigValue(GanvestPlugin.SpecialSummonChancePercent, 50), 0, 100);
            double specialRoll = _random.NextDouble();
            _specialSummonPending = freeSlots > 0 && specialRoll < specialChancePercent / 100.0;
            _pendingSummonCount = _specialSummonPending
                ? Mathf.Min(SpecialSummonCount, freeSlots)
                : Mathf.Min(NormalSummonCount, freeSlots);

            PluginLog($"Pepe summon roll: special={_specialSummonPending}, roll={specialRoll:0.000}, chance={specialChancePercent}%, freeSlots={freeSlots}, count={_pendingSummonCount}.");

            _nextSummonAt = Time.time + Mathf.Max(10f, ConfigValue(GanvestPlugin.PepeSummonCooldown, 25f));
            _summonEndsAt = Time.time + SummonWindup;
            _isSummoning = true;

            if (agent != null)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            FaceTarget(targetPlayer != null ? targetPlayer.transform.position : transform.position + transform.forward);
            SetAnimationState(AnimationState.Summon);
            AudioClip[] voiceClips = GanvestPlugin.VoiceClips;
            int summonClip = _specialSummonPending ? VoiceTongueTwister : VoicePepe;
            if (summonClip >= voiceClips.Length || voiceClips[summonClip] == null)
                summonClip = VoicePepe;
            if (summonClip < voiceClips.Length && voiceClips[summonClip] != null)
                PlayVoiceClientRpc(summonClip);
            else
                PlayVoiceClientRpc(VoiceFa);
            PluginLog(_specialSummonPending ? "Ganvest began the special triple Pepe summon." : "Ganvest began summoning Pepe.");
        }

        private void SpawnPepeGroup(int requestedCount)
        {
            if (!IsServer || !IsOwner || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
                return;

            GameObject? pepePrefab = GanvestPlugin.PepePrefab;
            if (pepePrefab == null)
            {
                PluginLog("Pepe prefab runtime reference was lost before the spawn phase; no minions were created.");
                return;
            }

            int limit = ConfiguredPepeLimit();
            int actualCount = GanvestPepeAI.ReserveSpawnSlots(Mathf.Max(0, requestedCount), limit);
            for (int i = 0; i < actualCount; i++)
            {
                float angle = (360f / Mathf.Max(1, actualCount)) * i + (float)(_random.NextDouble() * 40.0);
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * RandomSeconds(1.1f, 2.1f);
                Vector3 desired = transform.position + offset;
                Vector3 spawnPosition;
                bool hasSpawnPoint = NavMesh.SamplePosition(desired, out NavMeshHit hit, 4f, NavMesh.AllAreas);
                if (hasSpawnPoint)
                {
                    spawnPosition = hit.position;
                }
                else if (NavMesh.SamplePosition(transform.position, out NavMeshHit fallbackHit, 4f, NavMesh.AllAreas))
                {
                    spawnPosition = fallbackHit.position;
                }
                else
                {
                    GanvestPepeAI.ReleaseSpawnReservation();
                    PluginLog("Pepe summon skipped: no nearby NavMesh position was found.");
                    continue;
                }

                GameObject? pepe = null;
                NetworkObject? networkObject = null;
                try
                {
                    pepe = Instantiate(pepePrefab, spawnPosition, Quaternion.Euler(0f, angle, 0f));
                    networkObject = pepe.GetComponent<NetworkObject>();
                    GanvestPepeAI? pepeAI = pepe.GetComponent<GanvestPepeAI>();
                    if (networkObject == null || pepeAI == null)
                    {
                        GanvestPepeAI.ReleaseSpawnReservation();
                        PluginLog("Spawned Pepe prefab is missing NetworkObject or GanvestPepeAI; destroying invalid instance.");
                        Destroy(pepe);
                        continue;
                    }

                    pepeAI.SetCommanderNetworkObjectId(NetworkObjectId);
                    networkObject.Spawn(true);
                }
                catch (Exception exception)
                {
                    if (networkObject == null || !networkObject.IsSpawned)
                        GanvestPepeAI.ReleaseSpawnReservation();
                    if (pepe != null && (networkObject == null || !networkObject.IsSpawned))
                        Destroy(pepe);
                    PluginLog("Pepe spawn failed: " + exception.Message);
                }
            }
        }

        private void TryStunPlayer(PlayerControllerB player)
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            ulong clientId = player.playerClientId;
            if (StunCooldowns.TryGetValue(clientId, out float readyAt) && Time.time < readyAt)
                return;

            float cooldown = Mathf.Max(5f, ConfigValue(GanvestPlugin.StunCooldown, 12f));
            StunCooldowns[clientId] = Time.time + cooldown;
            _nextStunCheckAt = Time.time + 0.75f;
            float stunDuration = Mathf.Clamp(ConfigValue(GanvestPlugin.StunDuration, 1.6f), 0.3f, 4.0f);
            _stunAnimationEndsAt = Time.time + stunDuration;
            _talkAnimationEndsAt = 0f;
            SetAnimationState(AnimationState.Stun);
            PlayVoiceClientRpc(VoiceWatafa);

            StunPlayerClientRpc(clientId, stunDuration, new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            });

            int legBreakChance = Mathf.Clamp(ConfigValue(GanvestPlugin.LegBreakChancePercent, 10), 0, 100);
            if (!player.criticallyInjured && !GanvestLegInjury.IsApplied(player))
            {
                double legBreakRoll = _random.NextDouble();
                if (legBreakRoll < legBreakChance / 100.0)
                {
                    ApplyLegBreakClientRpc(clientId);
                    PluginLog($"Ganvest triggered a leg-break injury (roll={legBreakRoll:0.000}, chance={legBreakChance}%).");
                }
            }

            PluginLog($"Ganvest stunned a player for {stunDuration:0.00}s.");
        }

        [ClientRpc]
        private void JumpscareClientRpc(ulong clientId, ClientRpcParams clientRpcParams = default)
        {
            if (GanvestPlugin.EnableJumpscare == null || !GanvestPlugin.EnableJumpscare.Value)
                return;

            PlayerControllerB? localPlayer = GameNetworkManager.Instance != null
                ? GameNetworkManager.Instance.localPlayerController
                : null;
            if (localPlayer == null || localPlayer.playerClientId != clientId || localPlayer.isPlayerDead)
                return;

            float delay = Mathf.Clamp(ConfigValue(GanvestPlugin.JumpscareDelay, 0.25f), 0f, 2f);
            float volume = Mathf.Clamp01(ConfigValue(GanvestPlugin.JumpscareVolume, 0.35f));
            GanvestRuntimeHost.PlayJumpscare(delay, volume);
        }

        [ClientRpc]
        private void StunPlayerClientRpc(ulong clientId, float duration, ClientRpcParams clientRpcParams = default)
        {
            PlayerControllerB? localPlayer = GameNetworkManager.Instance != null
                ? GameNetworkManager.Instance.localPlayerController
                : null;
            if (localPlayer == null || localPlayer.playerClientId != clientId || localPlayer.isPlayerDead)
                return;

            StartCoroutine(StunLocalPlayer(localPlayer, duration));
        }

        private IEnumerator StunLocalPlayer(PlayerControllerB player, float duration)
        {
            bool wasDisabled = player.disableMoveInput;
            player.disableMoveInput = true;
            yield return new WaitForSeconds(Mathf.Clamp(duration, 0.3f, 4.0f));
            if (player != null)
                player.disableMoveInput = wasDisabled;
        }

        [ClientRpc]
        private void ApplyLegBreakClientRpc(ulong clientId)
        {
            StartOfRound? round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null)
                return;

            foreach (PlayerControllerB player in round.allPlayerScripts)
            {
                if (player == null || player.playerClientId != clientId || player.isPlayerDead)
                    continue;

                if (GanvestLegInjury.Apply(player))
                    GanvestLog.Info("Ganvest applied a broken-leg limp to the stunned player.");
                return;
            }
        }

        private void PlayEscapeWhisper(PlayerControllerB player)
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            ulong clientId = player.playerClientId;
            WhisperClientRpc(clientId, new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            });
            PluginLog("A player escaped Ganvest; targeted whisper sequence started.");
        }

        [ClientRpc]
        private void WhisperClientRpc(ulong clientId, ClientRpcParams clientRpcParams = default)
        {
            PlayerControllerB? localPlayer = GameNetworkManager.Instance != null
                ? GameNetworkManager.Instance.localPlayerController
                : null;
            if (localPlayer == null || localPlayer.playerClientId != clientId || localPlayer.isPlayerDead)
                return;

            StartCoroutine(PlayEscapeWhispers(localPlayer));
        }

        private IEnumerator PlayEscapeWhispers(PlayerControllerB player)
        {
            // Escape whispers use the four short callouts only. The ambient
            // koko-shneine-pepe recording stays intact and is never chopped up here.
            if (GanvestPlugin.VoiceClips == null || GanvestPlugin.VoiceClips.Length == 0)
                yield break;

            GameObject whisperObject = new GameObject("GanvestWhisperAudio");
            whisperObject.transform.SetParent(player.transform, false);
            whisperObject.transform.localPosition = Vector3.zero;

            AudioSource source = whisperObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 0.30f;

            AudioLowPassFilter lowPass = whisperObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 720f;
            lowPass.lowpassResonanceQ = 1.1f;

            AudioEchoFilter echo = whisperObject.AddComponent<AudioEchoFilter>();
            echo.delay = 72f;
            echo.decayRatio = 0.18f;
            echo.dryMix = 0.90f;
            echo.wetMix = 0.18f;

            for (int i = 0; i < 3; i++)
            {
                AudioClip? clip = GetRandomWhisperClip();
                if (clip != null)
                {
                    source.PlayOneShot(clip, 0.85f);
                    yield return new WaitForSeconds(Mathf.Clamp(clip.length, 0.9f, 2.8f) + 0.25f);
                }
                else
                {
                    yield return new WaitForSeconds(0.8f);
                }
            }

            float startVolume = source.volume;
            for (float elapsed = 0f; elapsed < 0.7f; elapsed += Time.deltaTime)
            {
                source.volume = Mathf.Lerp(startVolume, 0f, elapsed / 0.7f);
                yield return null;
            }
            Destroy(whisperObject);
        }

        private AudioClip? GetRandomWhisperClip()
        {
            AudioClip[] clips = GanvestPlugin.VoiceClips;
            int[] candidates = { VoiceFa, VoicePepe, VoiceShene, VoiceWatafa };
            int start = _random.Next(0, candidates.Length);
            for (int i = 0; i < candidates.Length; i++)
            {
                int candidate = candidates[(start + i) % candidates.Length];
                if (candidate < clips.Length && clips[candidate] != null)
                    return clips[candidate];
            }

            return null;
        }

        private void TickDancing()
        {
            if (agent != null)
            {
                agent.speed = 0f;
                agent.isStopped = true;
            }

            if (Time.time < _danceEndsAt)
                return;

            if (agent != null)
                agent.isStopped = false;
            SwitchToWandering();
        }

        private void BeginDance()
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            _danceEndsAt = Time.time + RandomSeconds(DanceMinDuration, DanceMaxDuration);
            if (currentSearch != null)
                StopSearch(currentSearch);

            if (agent != null)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }

            SwitchToBehaviourClientRpc((int)Mood.Dancing);
            SetAnimationState(AnimationState.Dance);
            PlayScheduledVoice();
            PluginLog("Mood changed: DANCING.");
        }

        private void SwitchToWandering()
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            _isObserving = false;
            _isSummoning = false;
            _pendingSummonCount = 0;
            _specialSummonPending = false;

            if (agent != null)
                agent.isStopped = false;

            SwitchToBehaviourClientRpc((int)Mood.Wandering);
            StartSearch(transform.position);
            _nextMoodCheck = Time.time + RandomSeconds(3.5f, 5.5f);
            SetAnimationState(AnimationState.Walk);
            PlayVoiceClientRpc(VoiceShene);
            PluginLog("Mood changed: WANDERING.");
        }

        private void FaceTarget(Vector3 targetPosition)
        {
            Vector3 direction = targetPosition - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 0.65f);
        }

        private static bool IsValidTarget(PlayerControllerB? player)
        {
            return player != null && !player.isPlayerDead;
        }

        public bool IsDeadForPepe => isEnemyDead;

        private static int ConfiguredPepeLimit()
        {
            return Mathf.Clamp(ConfigValue(GanvestPlugin.PepeMaxActive, 3), 1, 3);
        }

        public override void OnCollideWithPlayer(Collider other)
        {
            // Deliberately non-lethal: Ganvest itself never damages players.
            // The only player-impact effect is the short, telegraphed stun above.
        }

        public override void HitEnemy(int force = 1, PlayerControllerB? playerWhoHit = null, bool playHitSFX = false, int hitID = -1)
        {
            if (isEnemyDead)
                return;

            if (!IsServer || !IsOwner)
            {
                base.HitEnemy(force, playerWhoHit, playHitSFX, hitID);
                return;
            }

            // Preserve base hit feedback without allowing weapon force to
            // consume multiple points. Exactly four contacts are required.
            base.HitEnemy(0, playerWhoHit, playHitSFX, hitID);
            _shovelHitsRemaining = Mathf.Max(0, _shovelHitsRemaining - 1);
            enemyHP = _shovelHitsRemaining;
            PluginLog($"Ganvest was hit. Health remaining: {enemyHP}/4.");

            if (_shovelHitsRemaining <= 0 && !isEnemyDead)
            {
                if (searchCoroutine != null)
                    StopCoroutine(searchCoroutine);
                KillEnemyOnOwnerClient();
                PluginLog("Ganvest was killed after four hits.");
            }
        }

        [ClientRpc]
        public void PlayVoiceClientRpc(int clipIndex)
        {
            AudioClip[] clips = GanvestPlugin.VoiceClips;
            if (clips == null || clipIndex < 0 || clipIndex >= clips.Length)
                return;

            PlayVoiceClip(clips[clipIndex]);
        }

        [ClientRpc]
        private void PlayAmbientVoiceClientRpc()
        {
            PlayVoiceClip(GanvestPlugin.AmbientVoiceClip);
        }

        private void PlayVoiceClip(AudioClip? clip)
        {
            if (clip == null)
                return;

            EnsureVoiceSource();
            if (_voiceSource != null && !_voiceSource.isPlaying)
                _voiceSource.PlayOneShot(clip, Mathf.Clamp01(ConfigValue(GanvestPlugin.VoiceVolume, 0.95f)));
        }

        private void ApplyAnimationTrigger(int state)
        {
            Animator animator = creatureAnimator != null ? creatureAnimator : GetComponentInChildren<Animator>();
            if (animator == null)
                return;

            foreach (int triggerHash in AnimationTriggerHashes)
                animator.ResetTrigger(triggerHash);

            int trigger = GetAnimationTriggerHash(state);
            if (trigger != 0)
                animator.SetTrigger(trigger);
        }

        private static int GetAnimationTriggerHash(int state)
        {
            switch ((AnimationState)state)
            {
                case AnimationState.Walk: return TriggerWalk;
                case AnimationState.Run: return TriggerRun;
                case AnimationState.Observe: return TriggerObserve;
                case AnimationState.Summon: return TriggerSummon;
                case AnimationState.Talk: return TriggerTalk;
                case AnimationState.Stun: return TriggerStun;
                case AnimationState.Dance: return TriggerDance;
                case AnimationState.Idle: return TriggerIdle;
                case AnimationState.KillEnemy: return TriggerKillEnemy;
                default: return 0;
            }
        }

        private static bool TryParseAnimationState(string triggerName, out AnimationState state)
        {
            switch (triggerName)
            {
                case "Walk": state = AnimationState.Walk; return true;
                case "Run": state = AnimationState.Run; return true;
                case "Observe": state = AnimationState.Observe; return true;
                case "Summon": state = AnimationState.Summon; return true;
                case "Talk": state = AnimationState.Talk; return true;
                case "Stun": state = AnimationState.Stun; return true;
                case "Dance": state = AnimationState.Dance; return true;
                case "Idle": state = AnimationState.Idle; return true;
                case "KillEnemy": state = AnimationState.KillEnemy; return true;
                default: state = AnimationState.Idle; return false;
            }
        }

        // Retained for compatibility with other mods that may have called this public RPC.
        // New Ganvest transitions use the replicated animation-state NetworkVariable.
        [ClientRpc]
        public void PlayAnimationClientRpc(string triggerName)
        {
            if (TryParseAnimationState(triggerName, out AnimationState state))
                ApplyAnimationTrigger((int)state);
        }

        private void EnsureVoiceSource()
        {
            if (_voiceSource == null)
                _voiceSource = creatureVoice != null ? creatureVoice : GetComponent<AudioSource>();
            if (_voiceSource == null)
                _voiceSource = gameObject.AddComponent<AudioSource>();
            ConfigureVoiceSource(_voiceSource);
        }

        private static void ConfigureVoiceSource(AudioSource source)
        {
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2.5f;
            source.maxDistance = 32f;
        }

        private void PlayScheduledVoice()
        {
            if (!IsServer || !IsOwner || !IsSpawned)
                return;

            AudioClip[] clips = GanvestPlugin.VoiceClips;
            AudioClip? ambientVoice = GanvestPlugin.AmbientVoiceClip;

            if (_voiceSource != null && _voiceSource.isPlaying)
                return;

            bool useAmbientVoice = ambientVoice != null &&
                _random.NextDouble() < (currentBehaviourStateIndex == (int)Mood.Hunting ? 0.62 : 0.45);

            if (useAmbientVoice)
            {
                SetAnimationState(AnimationState.Talk);
                _talkAnimationEndsAt = Time.time + Mathf.Max(0.65f, ambientVoice!.length);
                PlayAmbientVoiceClientRpc();
                return;
            }

            int[] candidates = { VoiceFa, VoicePepe, VoiceShene, VoiceWatafa };
            int[] available = new int[candidates.Length];
            int availableCount = 0;
            foreach (int candidate in candidates)
            {
                if (candidate < clips.Length && clips[candidate] != null)
                    available[availableCount++] = candidate;
            }

            if (availableCount == 0)
                return;

            int clipIndex = available[_random.Next(availableCount)];
            AudioClip? clip = clips[clipIndex];
            if (clip == null)
                return;

            SetAnimationState(AnimationState.Talk);
            _talkAnimationEndsAt = Time.time + Mathf.Clamp(clip.length, 0.65f, 4.5f);
            PlayVoiceClientRpc(clipIndex);
        }

        private float RandomSeconds(float minimum, float maximum)
        {
            return minimum + (float)_random.NextDouble() * (maximum - minimum);
        }

        private float NextJumpscareCheckInterval()
        {
            return JumpscareCheckMinInterval +
                (float)_jumpscareRandom.NextDouble() * (JumpscareCheckMaxInterval - JumpscareCheckMinInterval);
        }

        private static float ConfigValue(BepInEx.Configuration.ConfigEntry<float> entry, float fallback)
        {
            return entry != null ? entry.Value : fallback;
        }

        private static int ConfigValue(BepInEx.Configuration.ConfigEntry<int> entry, int fallback)
        {
            return entry != null ? entry.Value : fallback;
        }

        private static void PluginLog(string message)
        {
            GanvestLog.Info(message);
        }
    }
}
