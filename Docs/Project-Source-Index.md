# 工程脚本与场景索引

本索引由 `Tools/Documentation/build_project_index.py` 静态读取生成。脚本索引为语法扫描，不替代 C# 编译器；场景表表示 YAML 中直接序列化的自有组件。Prefab 继承/覆盖需在 Unity 中重新导出配置确认最终有效值。

自有 C# 文件：190；总行数：21430。

## 脚本目录

| 文件 | 行数 | 类型 | 类/结构/枚举/接口 | 生命周期/方法入口 |
|---|---:|---|---|---|
| [Assets/Scripts/AI/ContactAttack.cs](../Assets/Scripts/AI/ContactAttack.cs) | 30 | 运行时 | ContactAttack | OnCollisionEnter2D, OnCollisionStay2D, TryHit |
| [Assets/Scripts/AI/DarknessWatcher.cs](../Assets/Scripts/AI/DarknessWatcher.cs) | 115 | 运行时 | DarknessWatcher | Awake, OnEnable, OnDisable, Update, OnVisionChanged, Evaluate, SetActivated, TryGetTarget, OnCollisionEnter2D, OnCollisionStay2D, TryContactDamage, ResetAfterDeath |
| [Assets/Scripts/AI/DarknessWatcherPresenter.cs](../Assets/Scripts/AI/DarknessWatcherPresenter.cs) | 61 | 运行时 | DarknessWatcherPresenter | Awake, OnEnable, OnDisable, LateUpdate, Refresh |
| [Assets/Scripts/AI/EnemyBrain.cs](../Assets/Scripts/AI/EnemyBrain.cs) | 74 | 运行时 | EnemyBrain, State | Awake, OnEnable, OnDisable, FixedUpdate, StopChasing |
| [Assets/Scripts/AI/IChaseTarget.cs](../Assets/Scripts/AI/IChaseTarget.cs) | 10 | 运行时 | IChaseTarget |  |
| [Assets/Scripts/AI/PatrolRoute.cs](../Assets/Scripts/AI/PatrolRoute.cs) | 63 | 运行时 | PatrolRoute | ResetProgress, TryGetOffset, Advance, OnDrawGizmosSelected |
| [Assets/Scripts/Audio/AudioCue.cs](../Assets/Scripts/Audio/AudioCue.cs) | 42 | 运行时 | AudioCue |  |
| [Assets/Scripts/Audio/AudioCueEndpoint.cs](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | 40 | 运行时 | AudioCueEndpoint | Play, Stop, Update, OnDisable |
| [Assets/Scripts/Audio/AudioCuePlayback.cs](../Assets/Scripts/Audio/AudioCuePlayback.cs) | 41 | 运行时 | AudioCuePlayback | Begin, Tick |
| [Assets/Scripts/Audio/EndingAudioDirector.cs](../Assets/Scripts/Audio/EndingAudioDirector.cs) | 65 | 运行时 | EndingAudioDirector | LateUpdate, OnDisable |
| [Assets/Scripts/Audio/GameplayAudioDirector.cs](../Assets/Scripts/Audio/GameplayAudioDirector.cs) | 434 | 运行时 | GameplayAudioDirector, RoomMusicBinding, MusicRequest | Matches, Resolve, RequestMusic, ReleaseMusic, ResolveMusicRequest, ResolveRoomIndex, ApplyChapterAudioPolicy, OnEnable, OnDisable, LateUpdate, UpdateTitleMusic, UpdateRoomMusic, UpdateAmbient, OnSenseChanged, OnDied, OnRevived, OnProjectileDamage, OnCharacterRevealed, PlayGoodEnding, PlayOrdinaryEnding, PlaySilenceEnding, PlayEnding, ResumeGameplayMusic |
| [Assets/Scripts/Audio/HearingRiskAudioFeedback.cs](../Assets/Scripts/Audio/HearingRiskAudioFeedback.cs) | 62 | 运行时 | HearingRiskAudioFeedback | OnEnable, LateUpdate, Play, ResetEpisode, OnDisable |
| [Assets/Scripts/Audio/MusicLibrary.cs](../Assets/Scripts/Audio/MusicLibrary.cs) | 22 | 运行时 | MusicLibrary | Resolve |
| [Assets/Scripts/Audio/MusicManager.cs](../Assets/Scripts/Audio/MusicManager.cs) | 181 | 运行时 | MusicManager | ApplyPauseFlags, Awake, Play, Stop, StartFade, Update, FinishFade, ApplyVolumes, OnDisable, OnValidate |
| [Assets/Scripts/Audio/NpcDialogueAudioFeedback.cs](../Assets/Scripts/Audio/NpcDialogueAudioFeedback.cs) | 180 | 运行时 | NpcDialogueAudioFeedback, NpcAudioBinding | LateUpdate, Resolve, UpdateDialogueFlow, StopPlayback, ResetConversation, OnDisable |
| [Assets/Scripts/Audio/PasswordAudioFeedback.cs](../Assets/Scripts/Audio/PasswordAudioFeedback.cs) | 55 | 运行时 | PasswordAudioFeedback | OnEnable, OnDisable, Play, OnOpened, OnConfirmation, OnClosed |
| [Assets/Scripts/Audio/PlayerFootstepAudio.cs](../Assets/Scripts/Audio/PlayerFootstepAudio.cs) | 62 | 运行时 | PlayerFootstepAudio, SurfaceBinding | BeginStairs, EndStairs, FixedUpdate, Update, OnDisable |
| [Assets/Scripts/Audio/ProjectileEmissionAudio.cs](../Assets/Scripts/Audio/ProjectileEmissionAudio.cs) | 28 | 运行时 | ProjectileEmissionAudio | OnEnable, Emitted, Update, OnDisable |
| [Assets/Scripts/Audio/SenseUnlockAudioFeedback.cs](../Assets/Scripts/Audio/SenseUnlockAudioFeedback.cs) | 113 | 运行时 | SenseUnlockAudioFeedback | OnEnable, OnSymbolStarted, OnSymbolCompleted, TryConsumeLegacyAcquisition, KindForIndex, OnPresentationCompleted, ResetPresentation, StopAudio, OnDisable |
| [Assets/Scripts/Audio/SfxLibrary.cs](../Assets/Scripts/Audio/SfxLibrary.cs) | 22 | 运行时 | SfxLibrary | Resolve |
| [Assets/Scripts/Audio/SfxManager.cs](../Assets/Scripts/Audio/SfxManager.cs) | 221 | 运行时 | SfxManager, Voice, PlaybackKey | Equals, GetHashCode, Awake, PlayOneShot, PlayLoop, Play, Acquire, IsLoopPlaying, FindLoop, StopLoop, StopOwner, StopAll, StopOneShots, SetOwnerPosition, Release, Update, ApplyVolumes, OnDisable, OnValidate |
| [Assets/Scripts/Audio/SmellRevealAudio.cs](../Assets/Scripts/Audio/SmellRevealAudio.cs) | 29 | 运行时 | SmellRevealAudio | OnEnable, Reveal, Update, OnDisable |
| [Assets/Scripts/Audio/UiAudioFeedback.cs](../Assets/Scripts/Audio/UiAudioFeedback.cs) | 35 | 运行时 | UiAudioFeedback | OnEnable, OnDisable, Play |
| [Assets/Scripts/Audio/WatcherActivationAudio.cs](../Assets/Scripts/Audio/WatcherActivationAudio.cs) | 30 | 运行时 | WatcherActivationAudio | OnEnable, Changed, OnDisable |
| [Assets/Scripts/Audio/WeatherAudioFeedback.cs](../Assets/Scripts/Audio/WeatherAudioFeedback.cs) | 39 | 运行时 | WeatherAudioFeedback | LateUpdate, OnDisable |
| [Assets/Scripts/Audio/WorldAudioRelay.cs](../Assets/Scripts/Audio/WorldAudioRelay.cs) | 238 | 运行时 | WorldAudioRelay | Awake, OnEnable, OnDisable, FixedUpdate, LateUpdate, UpdateBoxSound, UpdateChargeSound, UpdateEnemyNotice, UpdateEnemySteps, ResetEnemySampling, Emit, Stop |
| [Assets/Scripts/Ending/BadEndingCgSequence.cs](../Assets/Scripts/Ending/BadEndingCgSequence.cs) | 118 | 运行时 | BadEndingCgSequence | Awake, EnsureInitialized, PlaySequence, Current, LateUpdate, Render, Cancel, Rect, Stretch, Picture, OnDisable, OnDestroy |
| [Assets/Scripts/Ending/BadEndingRainGraphic.cs](../Assets/Scripts/Ending/BadEndingRainGraphic.cs) | 35 | 运行时 | BadEndingRainGraphic | Awake, SetTime, OnPopulateMesh |
| [Assets/Scripts/Ending/Editor/EndingChecks.cs](../Assets/Scripts/Ending/Editor/EndingChecks.cs) | 416 | Editor | EndingChecks | Get, Set, Check, Click, Run, Watch, Begin, FastScene, Guard, Reload, Die, Capture, Checks, CheckArenaBounds, AdvanceStage, FinishTimedChallenge, WaitForResult, CheckRefinedPatterns, ObserveNaturalPatterns, ObserveStationaryRisk |
| [Assets/Scripts/Ending/Editor/EndingSceneSetup.cs](../Assets/Scripts/Ending/Editor/EndingSceneSetup.cs) | 343 | Editor | EndingSceneSetup | Set, Number, Bool, Node, Install, BuildScene, UpgradeFixedArena, ReplaceDefault, ConfigureProjectileMaterial, ConfigureArena, BuildUi, InstallEntrance, PathOf, Wall, Line, Canvas, Rect, Stretch, Text, Button |
| [Assets/Scripts/Ending/Editor/EndingUiSetup.cs](../Assets/Scripts/Ending/Editor/EndingUiSetup.cs) | 271 | Editor | EndingUiSetup | Simplify, SimplifyAndCheck, UpgradeAndPreview, Capture, Upgrade, Style, Sprite, Panel, Move, Place, Border, CopyPause, Validate |
| [Assets/Scripts/Ending/EndingBarrage.cs](../Assets/Scripts/Ending/EndingBarrage.cs) | 286 | 运行时 | EndingBarrage, Pattern | CountActive, ResetSegment, AdvanceStage, ShatterSense, Clear, AscendAll, Interval, Update, SpawnVision, SpawnHearing, SpawnTouch, SpawnSmell, EmitTrace, Spawn |
| [Assets/Scripts/Ending/EndingBattle.cs](../Assets/Scripts/Ending/EndingBattle.cs) | 283 | 运行时 | EndingBattle, Phase, Outcome | Awake, Start, Update, CompleteCourse, LateUpdate, OnDied, DeathChoice, ContinueAfterDeath, ChooseAbandon, Abandon, Relinquish, RelinquishSpirit, RestartSegment, RestoreSenses, ConfigureArena, IsOutsideView, BeginTrueEnding, Ascent, Finish, Freeze, Unfreeze, ReturnToTitle, OnDestroy |
| [Assets/Scripts/Ending/EndingBloodBorder.cs](../Assets/Scripts/Ending/EndingBloodBorder.cs) | 101 | 运行时 | EndingBloodBorder | Awake, OnEnable, Update, Configure, ApplyAtTime, CacheImage, EnsureMaterial, OnRectTransformDimensionsChange, UpdateRectSize, OnDisable, OnDestroy, ReleaseMaterial |
| [Assets/Scripts/Ending/EndingContinueTextFlow.cs](../Assets/Scripts/Ending/EndingContinueTextFlow.cs) | 23 | 运行时 | EndingContinueTextFlow | Awake, OnEnable, ApplyAtTime |
| [Assets/Scripts/Ending/EndingEntrance.cs](../Assets/Scripts/Ending/EndingEntrance.cs) | 91 | 运行时 | EndingEntrance | CanEnter, OnTriggerEnter2D, Enter, OnDisable |
| [Assets/Scripts/Ending/EndingProjectile.cs](../Assets/Scripts/Ending/EndingProjectile.cs) | 173 | 运行时 | EndingProjectile | ConfigureRandomFlight, Launch, Ascend, Shatter, FixedUpdate, UpdateAppearance, SharedQuad |
| [Assets/Scripts/Ending/EndingView.cs](../Assets/Scripts/Ending/EndingView.cs) | 643 | 运行时 | EndingView, BirthMoment, CaptionState | Awake, Label, SenseName, ClearText, HideMenu, ShowStage, ShowEmptyWalk, Menu, ShowDeath, ShowSenses, ShowConfirm, ShowSpiritConfirm, ShowResult, Introduction, SenseLossNarration, DeathNarration, Say, ClearStoryDrumSubscription, ShowChapterTitle, SetChapterTitleAlpha, EnsureChapterTitleQuotes, CreateChapterTitleQuote, DestroyChapterTitleQuotes, FadeChapterTitle, Fade, PlayEnding, EndingDescription, QuoteParagraphs, PlayEndingNarrative, CanContinueEndingNarrative, ClearEndingTextSubscription, CanContinueEnding, CanContinueCg, CreateBadEndingCg, CreateGoodEndingCg, DirectChild, ApplyCgCaption, RestoreCgCaption, CancelGoodEndingCg, PlayClip, OnVideoError, OnVideoEnded, OnDisable, OnDestroy |
| [Assets/Scripts/Ending/GoodEndingCgSequence.cs](../Assets/Scripts/Ending/GoodEndingCgSequence.cs) | 252 | 运行时 | GoodEndingCgSequence, LayerEntry, LayerState | Awake, EnsureInitialized, BeginSequence, RevealSense, RevealLayers, EndSequence, FadeRoot, CanPresent, LateUpdate, Cancel, OnDisable, OnDestroy |
| [Assets/Scripts/Level01/Editor/Level01CgTimelineWindow.cs](../Assets/Scripts/Level01/Editor/Level01CgTimelineWindow.cs) | 695 | Editor | Level01CgTimelineWindow | OpenWindow, OnEnable, OnDisable, OnSceneOpened, OnPlayModeChanged, OnUndoRedo, FindSequence, RefreshAsset, ClampSelection, OnGUI, DrawBinding, BindAssetToSequence, OpenGameScene, DrawShotRow, DrawListActions, DeleteSelectedShot, SaveTimelineAsset, SaveSequenceScene, AddShot, Set, DrawDetails, PositiveField, DrawSettings, DrawPreview, TimelineTime, SeekTimeline, DrawPreviewStage, ImportImage, EnsureFolder, TickPreview, StopPreview, DrawRelatedText, PickupUsesSequence, DrawTrigger, ToggleExpanded, HierarchyPath |
| [Assets/Scripts/Level01/Level01CgLayout.cs](../Assets/Scripts/Level01/Level01CgLayout.cs) | 97 | 运行时 | Level01CgLayout, Frame | DefaultPanels, Ease, Alpha, CaptionRect, Build, Fit, Panels, Add |
| [Assets/Scripts/Level01/Level01CgTimeline.cs](../Assets/Scripts/Level01/Level01CgTimeline.cs) | 98 | 运行时 | Level01CgTimeline, Effect, Shot | NextEnabled, PreviousEnabled, Validate |
| [Assets/Scripts/Level01/Level01CgTimelinePlayback.cs](../Assets/Scripts/Level01/Level01CgTimelinePlayback.cs) | 143 | 运行时 | Level01CgTimelinePlayback | Tick, Enter, Render, Rect, Position, Dispose |
| [Assets/Scripts/Level01/Level01ComicSequence.cs](../Assets/Scripts/Level01/Level01ComicSequence.cs) | 337 | 运行时 | Level01ComicSequence | Begin, Tick, SetTransitionProgress, Cancel, AssetsReady, HasTextures, EnsureView, Render, BuildOriginalPages, RenderOriginalPages, OriginalPanel, SetOpacity, SetPage, TexturePanel, Page, Rect, Ease, Hide, OnDisable, OnDestroy |
| [Assets/Scripts/Level01/Level01VisionCgSequence.cs](../Assets/Scripts/Level01/Level01VisionCgSequence.cs) | 390 | 运行时 | Level01VisionCgSequence, Stage | Awake, Begin, BeginEditableTimeline, Tick, CompleteSequence, Cancel, ReferencesReady, ShowPortrait, ShowComicPageText, SetStage, Progress, Ease, Duration, SetVisual, UpdateAspect, OnMessageEnded, UnsubscribeText, HideVisuals, ReleaseMaterial, OnDisable, OnDestroy |
| [Assets/Scripts/Level02/Level02HearingMonologue.cs](../Assets/Scripts/Level02/Level02HearingMonologue.cs) | 56 | 运行时 | Level02HearingMonologue | OnEnable, OnSenseChanged, Update, Cancel, OnDisable |
| [Assets/Scripts/Level02/Level02SnowEntranceSequence.cs](../Assets/Scripts/Level02/Level02SnowEntranceSequence.cs) | 285 | 运行时 | Level02SnowEntranceSequence | CanPlay, OnStarted, PlayBeforeCommit, OnTransferCommitted, GetTransferMessages, LateUpdate, StartWind, MixWind, Animate, Current, EnsureView, FrameArt, MakeRect, Stretch, HideArt, Clear, OnDisable, OnDestroy |
| [Assets/Scripts/Level02/Level02SnowmanDialogue.cs](../Assets/Scripts/Level02/Level02SnowmanDialogue.cs) | 89 | 运行时 | Level02SnowmanDialogue | OnEnable, OnStarted, OnSenseChanged, OnEnded, TryGetDialogue, OnDisable |
| [Assets/Scripts/Level02/Level02SnowOwlDialogueAudioFeedback.cs](../Assets/Scripts/Level02/Level02SnowOwlDialogueAudioFeedback.cs) | 65 | 运行时 | Level02SnowOwlDialogueAudioFeedback | LateUpdate, StopCalls, OnDisable |
| [Assets/Scripts/Level03/Chapter03EntranceSequence.cs](../Assets/Scripts/Level03/Chapter03EntranceSequence.cs) | 217 | 运行时 | Chapter03EntranceSequence | Awake, Begin, Play, FrameArt, LateUpdate, Mix, Hold, Animate, Current, Clear, OnDisable |
| [Assets/Scripts/Level03/Level03FallComicSequence.cs](../Assets/Scripts/Level03/Level03FallComicSequence.cs) | 219 | 运行时 | Level03FallComicSequence | CanPlay, OnStarted, PlayBeforeCommit, Clear, ResetVisual, Hide, Fade, IsCurrent, LateUpdate, EnsureView, FitWholePage, MakeRect, OnDisable, OnDestroy |
| [Assets/Scripts/Level03/Level03FoxChant.cs](../Assets/Scripts/Level03/Level03FoxChant.cs) | 138 | 运行时 | Level03FoxChant | Awake, OnEnable, OnDisable, OnCheckpointChanged, Update, OnLineEnded, StopEntryVoice, Suspend, Cancel |
| [Assets/Scripts/Level03/Level03FoxPortraitFraming.cs](../Assets/Scripts/Level03/Level03FoxPortraitFraming.cs) | 111 | 运行时 | Level03FoxPortraitFraming | Reset, LateUpdate, ShouldFrame, SaveLayout, RestoreLayout, OnDisable, OnDestroy |
| [Assets/Scripts/Level03/Level03FoxStory.cs](../Assets/Scripts/Level03/Level03FoxStory.cs) | 317 | 运行时 | Level03FoxStory | Awake, TryRestoreLegacyMinimumFall, OnEnable, OnDisable, StopMetFoxSong, OnConversationStarted, OnSenseChanged, OnConversationEnded, TryGetDialogue, Npc, Player, AcceptsBranch, OnTransferCommitted, GetTransferMessages, ArmDeparture, Update |
| [Assets/Scripts/Level04/Chapter04EntranceComicSequence.cs](../Assets/Scripts/Level04/Chapter04EntranceComicSequence.cs) | 267 | 运行时 | Chapter04EntranceComicSequence, Panel | CanPlay, AssetsReady, OnStarted, PlayBeforeCommit, Clear, CaptureFocus, RestoreFocus, Current, Fade, HideVisual, LateUpdate, Render, EnsureView, MakeRect, OnDisable, OnDestroy |
| [Assets/Scripts/Level04/FactoryArrivalStory.cs](../Assets/Scripts/Level04/FactoryArrivalStory.cs) | 140 | 运行时 | FactoryArrivalStory | OnEnable, OnTransferCommitted, GetTransferMessages, Update, EnsureTitle, HideTitle, Cancel, OnDisable, OnDestroy |
| [Assets/Scripts/Opening/DialogueCameraSequence.cs](../Assets/Scripts/Opening/DialogueCameraSequence.cs) | 165 | 运行时 | DialogueCameraSequence | Begin, Update, ReturnToPlayer, ApplyCameraPose, CancelAndRestore, RestoreCamera, OnDisable, OnDestroy |
| [Assets/Scripts/Opening/DialogueCameraSequence.Preview.cs](../Assets/Scripts/Opening/DialogueCameraSequence.Preview.cs) | 117 | 运行时 | DialogueCameraSequence | StartPreview, StopPreview, UpdatePreviewGraph, BuildPreviewGraph, OnDidApplyAnimationProperties, RefreshPreview, ApplyPreviewPose, OnPreviewPlayModeChanged, OnPreviewSceneSaving, RegisterPreviewProperty |
| [Assets/Scripts/Opening/Editor/DialogueCameraSequenceEditor.cs](../Assets/Scripts/Opening/Editor/DialogueCameraSequenceEditor.cs) | 80 | Editor | DialogueCameraSequenceEditor | OnInspectorGUI, IsCameraBlendTrack |
| [Assets/Scripts/Opening/Editor/OpeningFramingChecks.cs](../Assets/Scripts/Opening/Editor/OpeningFramingChecks.cs) | 79 | Editor | OpeningFramingChecks | Run, Capture |
| [Assets/Scripts/Opening/Editor/OpeningIntegrationSetup.cs](../Assets/Scripts/Opening/Editor/OpeningIntegrationSetup.cs) | 139 | Editor | OpeningIntegrationSetup | Run, RepairArrivalWall, ResolveArrivalWall, Set, SetBool |
| [Assets/Scripts/Opening/Editor/OpeningPreludeChecks.cs](../Assets/Scripts/Opening/Editor/OpeningPreludeChecks.cs) | 116 | Editor | OpeningPreludeChecks | Run, LaunchNewGame, Tick, CheckVisionHints, Finish |
| [Assets/Scripts/Opening/Editor/OpeningPreludeSetup.cs](../Assets/Scripts/Opening/Editor/OpeningPreludeSetup.cs) | 129 | Editor | OpeningPreludeSetup | Install, Label, ConfigureHints, Presenter, Set |
| [Assets/Scripts/Opening/Editor/OpeningSequenceChecks.cs](../Assets/Scripts/Opening/Editor/OpeningSequenceChecks.cs) | 75 | Editor | OpeningSequenceChecks | Run, NewState, Advance, Check |
| [Assets/Scripts/Opening/Editor/ReferenceFlightChecks.cs](../Assets/Scripts/Opening/Editor/ReferenceFlightChecks.cs) | 41 | Editor | ReferenceFlightChecks | Run, Require |
| [Assets/Scripts/Opening/Editor/ReferenceFlightSceneBuilder.cs](../Assets/Scripts/Opening/Editor/ReferenceFlightSceneBuilder.cs) | 71 | Editor | ReferenceFlightSceneBuilder | Build |
| [Assets/Scripts/Opening/Editor/SymbolPresentationSceneBuilder.cs](../Assets/Scripts/Opening/Editor/SymbolPresentationSceneBuilder.cs) | 108 | Editor | SymbolPresentationSceneBuilder | Build, MakeSymbol, Set, SetArray |
| [Assets/Scripts/Opening/FlightGuideVisual.cs](../Assets/Scripts/Opening/FlightGuideVisual.cs) | 112 | 运行时 | FlightGuideVisual | Evaluate, EnsureLines, Arc, OnDestroy |
| [Assets/Scripts/Opening/OpeningPrelude.cs](../Assets/Scripts/Opening/OpeningPrelude.cs) | 186 | 运行时 | OpeningPrelude | OnEnable, OnSenseChanged, Prepare, Start, LateUpdate, OnDiagnosticCharacter, HideHint, OnDisable |
| [Assets/Scripts/Opening/OpeningSequenceController.cs](../Assets/Scripts/Opening/OpeningSequenceController.cs) | 202 | 运行时 | OpeningSequenceController | SetExitSpeed, ReleaseTo, SetSpawnTarget, Start, SkipToGameplay, OnEnable, Initialize, AlignToSpawnTarget, Update, HideDecorations, OnDisable, OnGUI |
| [Assets/Scripts/Opening/OpeningSequenceState.cs](../Assets/Scripts/Opening/OpeningSequenceState.cs) | 153 | 运行时 | OpeningSequenceState, Phase | Step, Tick, Smoother, Enter |
| [Assets/Scripts/Opening/OpeningSuspendedDiamond.cs](../Assets/Scripts/Opening/OpeningSuspendedDiamond.cs) | 446 | 运行时 | OpeningSuspendedDiamond | SequenceWorldPosition, ShiftHost, SyncVisualRoot, HandOffDiamond, ResetSequence, SetSequencePose, OnEnable, LateUpdate, UpdateLayoutDimensions, CreateVisuals, CreateLine, RenderFrame, RingPoint, SmoothThread, DrawEnvironment, SetThreadAppearance, ViewPoint, SetAppearance, OnDisable, Release |
| [Assets/Scripts/Opening/OpeningSymbolSequence.cs](../Assets/Scripts/Opening/OpeningSymbolSequence.cs) | 27 | 运行时 | OpeningSymbolSequence | Evaluate |
| [Assets/Scripts/Opening/OpeningTextCues.cs](../Assets/Scripts/Opening/OpeningTextCues.cs) | 64 | 运行时 | OpeningTextCues, Moment, Entry | LateUpdate, Reached |
| [Assets/Scripts/Opening/OpeningThreadDynamics.cs](../Assets/Scripts/Opening/OpeningThreadDynamics.cs) | 99 | 运行时 | OpeningThreadDynamics | Step |
| [Assets/Scripts/Opening/ReferenceFlightPose.cs](../Assets/Scripts/Opening/ReferenceFlightPose.cs) | 48 | 运行时 | ReferenceFlightPose | Ease, Segment |
| [Assets/Scripts/Opening/SymbolPresentationSandbox.cs](../Assets/Scripts/Opening/SymbolPresentationSandbox.cs) | 175 | 运行时 | SymbolPresentationSandbox | Start, RestartFlight, Update, SampleFlight, EnterUnlockView, ApplyFlight, BeginAutomaticFlight, ApplyReferenceFlight, OnGUI |
| [Assets/Scripts/Player/HearingNoiseLoad.cs](../Assets/Scripts/Player/HearingNoiseLoad.cs) | 56 | 运行时 | HearingNoiseLoad | Awake, OnEnable, OnDisable, Update, ResetLoad |
| [Assets/Scripts/Player/HearingNoisePresenter.cs](../Assets/Scripts/Player/HearingNoisePresenter.cs) | 152 | 运行时 | HearingNoisePresenter | Awake, OnEnable, OnDisable, OnSenseChanged, LateUpdate, UpdateAudio, StopAudio, OnGUI |
| [Assets/Scripts/Player/HearingPresenter.cs](../Assets/Scripts/Player/HearingPresenter.cs) | 167 | 运行时 | HearingPresenter, Voice | SetUnlockProgress, OnEnable, OnDisable, LateUpdate, Present, Clear, Release |
| [Assets/Scripts/Player/InteractionController.cs](../Assets/Scripts/Player/InteractionController.cs) | 166 | 运行时 | InteractionController | OnEnable, OnDisable, CanReach, Update, RefreshAvailableInteraction, FindTerminal, FindCandidate, HandleInput, EndConversation |
| [Assets/Scripts/Player/PlayerAppearance.cs](../Assets/Scripts/Player/PlayerAppearance.cs) | 91 | 运行时 | PlayerAppearance | SetUnlockCompression, OnEnable, OnDisable, OnChanged, Refresh, OnValidate, Reset |
| [Assets/Scripts/Player/PlayerCameraFollow.cs](../Assets/Scripts/Player/PlayerCameraFollow.cs) | 34 | 运行时 | PlayerCameraFollow | BeginFollowing, LateUpdate, SnapToTarget |
| [Assets/Scripts/Player/PlayerController.cs](../Assets/Scripts/Player/PlayerController.cs) | 102 | 运行时 | PlayerController | TryToggleSense, Reset, Awake, CacheReferences, Update, ApplyToggle, OnApplicationFocus, OnApplicationPause, OnDisable, StopAndClearInput |
| [Assets/Scripts/Player/PlayerHealthPresenter.cs](../Assets/Scripts/Player/PlayerHealthPresenter.cs) | 24 | 运行时 | PlayerHealthPresenter | Awake, OnGUI |
| [Assets/Scripts/Player/PlayerInputFrame.cs](../Assets/Scripts/Player/PlayerInputFrame.cs) | 25 | 运行时 | PlayerInputFrame |  |
| [Assets/Scripts/Player/PlayerInputReader.cs](../Assets/Scripts/Player/PlayerInputReader.cs) | 101 | 运行时 | PlayerInputReader | ResetFocusProbe, SetVirtualMove, SetVirtualSprint, QueueInteract, ClearVirtualInput, ReadFrame, OnDisable, OnApplicationFocus, OnApplicationPause |
| [Assets/Scripts/Player/PlayerRespawn.cs](../Assets/Scripts/Player/PlayerRespawn.cs) | 424 | 运行时 | PlayerRespawn, EnemyPose | Awake, OnEnable, OnDisable, TryRetry, TrySetRespawnPoint, CanChangeCheckpoint, CommitCheckpoint, TryActivateCheckpoint, RestoreCheckpoint, TryTransfer, CommitTransfer, TryBeginCheckpointTransition, PlayCheckpointTransition, EndCheckpointTransition, TryRelocate, FixedUpdate, OverlapsPlayer, RememberArrivalEnds, OnDied, WaitAndRespawn, CompleteRespawn, Teleport, OnDrawGizmosSelected |
| [Assets/Scripts/Player/PlayerWalkAnimator.cs](../Assets/Scripts/Player/PlayerWalkAnimator.cs) | 76 | 运行时 | PlayerWalkAnimator | Awake, OnEnable, FixedUpdate, Update |
| [Assets/Scripts/Player/ScentTrailEmitter.cs](../Assets/Scripts/Player/ScentTrailEmitter.cs) | 57 | 运行时 | ScentTrailEmitter | Awake, OnEnable, OnDisable, BreakTrail, LateUpdate |
| [Assets/Scripts/Player/SmellPresenter.cs](../Assets/Scripts/Player/SmellPresenter.cs) | 179 | 运行时 | SmellPresenter | SetUnlockRadius, Awake, OnDisable, Hide, LateUpdate, DrawMarker, AddMist |
| [Assets/Scripts/Player/TouchDamageReceiver.cs](../Assets/Scripts/Player/TouchDamageReceiver.cs) | 45 | 运行时 | TouchDamageReceiver | Awake, ReceiveProjectile |
| [Assets/Scripts/Player/TouchInteractor.cs](../Assets/Scripts/Player/TouchInteractor.cs) | 105 | 运行时 | TouchInteractor | Awake, OnEnable, OnDisable, OnChanged, PushOverlappingBoxes, FixedUpdate, Refresh, ApplyAll, Usable, SetIgnored |
| [Assets/Scripts/Player/WallContactProbe.cs](../Assets/Scripts/Player/WallContactProbe.cs) | 22 | 运行时 | WallContactProbe | OnCollisionEnter2D, OnCollisionStay2D, Report |
| [Assets/Scripts/Senses/Editor/SenseControllerEditor.cs](../Assets/Scripts/Senses/Editor/SenseControllerEditor.cs) | 44 | Editor | SenseControllerEditor | OnInspectorGUI |
| [Assets/Scripts/Senses/HeardSound.cs](../Assets/Scripts/Senses/HeardSound.cs) | 16 | 运行时 | HeardSound |  |
| [Assets/Scripts/Senses/HearingSensor.cs](../Assets/Scripts/Senses/HearingSensor.cs) | 57 | 运行时 | HearingSensor | OnEnable, OnDisable, OnChanged, Collect, CompareStrength |
| [Assets/Scripts/Senses/SenseChange.cs](../Assets/Scripts/Senses/SenseChange.cs) | 21 | 运行时 | SenseChange |  |
| [Assets/Scripts/Senses/SenseController.cs](../Assets/Scripts/Senses/SenseController.cs) | 70 | 运行时 | SenseController | Awake, IsUnlocked, IsEnabled, Unlock, TrySetEnabled, TryToggle, RestoreUnlocked, OnValidate |
| [Assets/Scripts/Senses/SenseKind.cs](../Assets/Scripts/Senses/SenseKind.cs) | 15 | 运行时 | SenseKind |  |
| [Assets/Scripts/Senses/SenseState.cs](../Assets/Scripts/Senses/SenseState.cs) | 54 | 运行时 | SenseState | IsUnlocked, IsEnabled, Unlock, TrySetEnabled, ValidateSingle |
| [Assets/Scripts/Senses/VisionLink.cs](../Assets/Scripts/Senses/VisionLink.cs) | 82 | 运行时 | VisionLink | OnEnable, OnDisable, OnInvalidated, Bind, Subscribe, Unsubscribe, RefreshVisibility, TryGetTarget |
| [Assets/Scripts/Senses/VisionPresenter.cs](../Assets/Scripts/Senses/VisionPresenter.cs) | 43 | 运行时 | VisionPresenter | OnEnable, OnDisable, OnChanged, Refresh |
| [Assets/Scripts/Senses/VisionSensor.cs](../Assets/Scripts/Senses/VisionSensor.cs) | 70 | 运行时 | VisionSensor | Awake, OnEnable, OnDisable, OnSenseChanged, CanSee, OnDrawGizmosSelected |
| [Assets/Scripts/UI/AudioPreferences.cs](../Assets/Scripts/UI/AudioPreferences.cs) | 59 | 运行时 | AudioPreferences | MusicVolume, EffectsVolume, PlaybackVolume, Reset, Load, SetMusic, SetEffects, Flush |
| [Assets/Scripts/UI/AudioSettingsPanel.cs](../Assets/Scripts/UI/AudioSettingsPanel.cs) | 37 | 运行时 | AudioSettingsPanel | Awake, OnEnable, OnDisable, Open, Close |
| [Assets/Scripts/UI/AudioVolumeSource.cs](../Assets/Scripts/UI/AudioVolumeSource.cs) | 21 | 运行时 | AudioVolumeSource, Channel | Awake, OnEnable, OnDisable, Apply |
| [Assets/Scripts/UI/ChargeProgressPresenter.cs](../Assets/Scripts/UI/ChargeProgressPresenter.cs) | 41 | 运行时 | ChargeProgressPresenter | Awake, OnGUI |
| [Assets/Scripts/UI/CheckpointTransitionPresenter.cs](../Assets/Scripts/UI/CheckpointTransitionPresenter.cs) | 111 | 运行时 | CheckpointTransitionPresenter | Awake, Cover, ShowMessages, Reveal, Clear, Fade, IsCurrent, OnDisable |
| [Assets/Scripts/UI/CreditsPanel.cs](../Assets/Scripts/UI/CreditsPanel.cs) | 164 | 运行时 | CreditsPanel | Awake, OnEnable, OnDisable, Update, Open, EnsureView, UpdateLayout, NewRect, Close |
| [Assets/Scripts/UI/DeathTextRelay.cs](../Assets/Scripts/UI/DeathTextRelay.cs) | 107 | 运行时 | DeathTextRelay | Awake, OnEnable, OnDisable, OnDied, PlayBlackScreen, Fade, ReleaseBlackScreen, ClearCover |
| [Assets/Scripts/UI/Editor/SmileyPixelOutlineSetup.cs](../Assets/Scripts/UI/Editor/SmileyPixelOutlineSetup.cs) | 179 | Editor | SmileyPixelOutlineSetup, MaterialRequest, MaterialReport | PollMaterialRequest, RebuildFontWithPixelOutline, ConfigureMaterial |
| [Assets/Scripts/UI/GameTypography.cs](../Assets/Scripts/UI/GameTypography.cs) | 27 | 运行时 | GameTypography | ResetCache, Apply |
| [Assets/Scripts/UI/MobileContextActionButton.cs](../Assets/Scripts/UI/MobileContextActionButton.cs) | 136 | 运行时 | MobileContextActionButton, Gesture | Reset, Awake, CacheReferences, OnEnable, Update, RefreshContext, OnPointerDown, OnPointerUp, OnPointerExit, CancelInput, ReleaseGesture, OnDisable, OnApplicationFocus, OnApplicationPause |
| [Assets/Scripts/UI/MobileControlsView.cs](../Assets/Scripts/UI/MobileControlsView.cs) | 133 | 运行时 | MobileControlsView | Reset, Awake, OnEnable, CacheReferences, Update, Refresh, ApplySafeArea, ReleaseAllInput, OnApplicationFocus, OnApplicationPause, OnDisable |
| [Assets/Scripts/UI/MobileJoystick.cs](../Assets/Scripts/UI/MobileJoystick.cs) | 91 | 运行时 | MobileJoystick | Reset, Awake, OnPointerDown, OnDrag, ApplyPointer, OnPointerUp, CancelInput, Update, OnDisable, OnApplicationFocus, OnApplicationPause |
| [Assets/Scripts/UI/NarrativeQuotation.cs](../Assets/Scripts/UI/NarrativeQuotation.cs) | 18 | 运行时 | NarrativeQuotation | Wrap |
| [Assets/Scripts/UI/NpcDialogueView.cs](../Assets/Scripts/UI/NpcDialogueView.cs) | 252 | 运行时 | NpcDialogueView | Awake, OnDisable, Update, LateUpdate, UseHalfBodyPortrait, RestorePortraitLayout, ShowLine, CompleteLine, HideDialogue, FadeOutDialogue, Continue, Close, UpdateContinueHint, SetPortrait, SetPrompt, SetText, Hide |
| [Assets/Scripts/UI/PasswordDigitSlot.cs](../Assets/Scripts/UI/PasswordDigitSlot.cs) | 53 | 运行时 | PasswordDigitSlot | Bind, ShowDigit, OnBeginDrag, OnEndDrag, OnDisable, OnDrag, OnScroll |
| [Assets/Scripts/UI/PasswordPanel.cs](../Assets/Scripts/UI/PasswordPanel.cs) | 133 | 运行时 | PasswordPanel | Awake, BindSlots, OnEnable, OnDisable, Open, StepDigit, ConfirmFromButton, Confirm, Close, SetVisible, Refresh, Update |
| [Assets/Scripts/UI/PauseMenuController.cs](../Assets/Scripts/UI/PauseMenuController.cs) | 108 | 运行时 | PauseMenuController | Awake, Update, HandleEscape, Open, Resume, Retry, LateUpdate, OnDisable, SetVisible |
| [Assets/Scripts/UI/ProjectileHitPresenter.cs](../Assets/Scripts/UI/ProjectileHitPresenter.cs) | 123 | 运行时 | ProjectileHitPresenter | Awake, OnEnable, OnDisable, OnDamaged, Update, Refresh, Clear |
| [Assets/Scripts/UI/SaveMenuController.cs](../Assets/Scripts/UI/SaveMenuController.cs) | 191 | 运行时 | SaveMenuController, Mode | Awake, OnEnable, OnDisable, Start, Update, NewGame, ContinueGame, SaveGame, OpenSettings, ChooseSlot1, ChooseSlot2, ChooseSlot3, OpenSlots, ChooseSlot, ConfirmOverwrite, CancelOverwrite, ExecuteSelection, LoadGame, HandleBack, ClosePanels, ReturnToTitle, LoadTitle, QuitGame, ShowStatus |
| [Assets/Scripts/UI/ScreenTextCue.cs](../Assets/Scripts/UI/ScreenTextCue.cs) | 18 | 运行时 | ScreenTextCue | TryPlay, TryPlayQuoted, Play |
| [Assets/Scripts/UI/ScreenTextPresenter.cs](../Assets/Scripts/UI/ScreenTextPresenter.cs) | 202 | 运行时 | ScreenTextPresenter | Awake, ConfigureTiming, ConfigureWholeLineFade, Show, BeginMessage, Clear, HideCurrent, Update, UpdateWholeLineFade, OnDisable |
| [Assets/Scripts/UI/SenseToggleButton.cs](../Assets/Scripts/UI/SenseToggleButton.cs) | 68 | 运行时 | SenseToggleButton | OnEnable, OnDisable, OnSenseChanged, LateUpdate, Toggle, Refresh |
| [Assets/Scripts/UI/SenseUnlockPresentation.cs](../Assets/Scripts/UI/SenseUnlockPresentation.cs) | 325 | 运行时 | SenseUnlockPresentation, Step | Play, PlayReverse, Awake, ChangeStep, Update, DrawSymbol, DrawAwakening, Evaluate, Cancel, Finish, OnDisable, HideAll, SetBackdrop, OnDestroy |
| [Assets/Scripts/UI/SingingNpcPromptView.cs](../Assets/Scripts/UI/SingingNpcPromptView.cs) | 147 | 运行时 | SingingNpcPromptView, TargetBinding | Awake, OnEnable, OnDisable, CacheReferences, Present, LateUpdate, HideImmediately |
| [Assets/Scripts/UI/SmellHintPresenter.cs](../Assets/Scripts/UI/SmellHintPresenter.cs) | 62 | 运行时 | SmellHintPresenter | Awake, OnDisable, Update, OnGUI |
| [Assets/Scripts/UI/SymbolStrokeReveal.cs](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | 42 | 运行时 | SymbolStrokeReveal | Configure, Awake, OnValidate, SetProgress |
| [Assets/Scripts/World/ActorMotor2D.cs](../Assets/Scripts/World/ActorMotor2D.cs) | 88 | 运行时 | ActorMotor2D | Reset, Awake, SetMoveIntent, Face, Stop, BeginMoving, FixedUpdate, OnDisable |
| [Assets/Scripts/World/ActorOverlapArea.cs](../Assets/Scripts/World/ActorOverlapArea.cs) | 51 | 运行时 | ActorOverlapArea | Reset, HasActor, OnDisable |
| [Assets/Scripts/World/AmbientProjectile.cs](../Assets/Scripts/World/AmbientProjectile.cs) | 101 | 运行时 | AmbientProjectile | SetFlightBounds, Launch, FixedUpdate, TryImpact, CompareDistance |
| [Assets/Scripts/World/AmbientProjectileEmitter.cs](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | 102 | 运行时 | AmbientProjectileEmitter | OnEnable, Update, Emit, Sample, OnDestroy, OnDrawGizmosSelected |
| [Assets/Scripts/World/AmbientProjectileVisual.cs](../Assets/Scripts/World/AmbientProjectileVisual.cs) | 126 | 运行时 | AmbientProjectileVisual | Awake, Begin, CreateFragments, Register, Update, BreakApart, Finish, OnDestroy |
| [Assets/Scripts/World/CartoonAnimatedTile.cs](../Assets/Scripts/World/CartoonAnimatedTile.cs) | 28 | 运行时 | CartoonAnimatedTile | Configure, GetTileAnimationData |
| [Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs) | 91 | 运行时 | CartoonCourtyardMechanismVisual | Configure, OnEnable, Start, LateUpdate, RefreshVisuals, OnDisable |
| [Assets/Scripts/World/ChargeAreaVisual.cs](../Assets/Scripts/World/ChargeAreaVisual.cs) | 116 | 运行时 | ChargeAreaVisual | Awake, OnEnable, CreateLine, LateUpdate, Refresh, UpdateGeometry, Apply, OnDisable, OnDestroy |
| [Assets/Scripts/World/CheckpointTransferSequence.cs](../Assets/Scripts/World/CheckpointTransferSequence.cs) | 61 | 运行时 | CheckpointTransferSequence, ICheckpointTransferStory | CanPlay, OnStarted, PlayBeforeCommit, Clear, OnCommitted, ResolveMessages, TryGetStory |
| [Assets/Scripts/World/CourtyardSunlight.cs](../Assets/Scripts/World/CourtyardSunlight.cs) | 87 | 运行时 | CourtyardSunlight | Awake, OnEnable, OnDisable, OnSenseChanged, RefreshVisibility, SetVisible, RefreshVolume, LateUpdate |
| [Assets/Scripts/World/CourtyardSunShafts.cs](../Assets/Scripts/World/CourtyardSunShafts.cs) | 176 | 运行时 | CourtyardSunShafts | OnEnable, OnDisable, OnValidate, OnSenseChanged, Update, LateUpdate, ApplySettings, RefreshVisibility, SetVisible, RefreshVolume, Clip |
| [Assets/Scripts/World/DialogueFlow.cs](../Assets/Scripts/World/DialogueFlow.cs) | 230 | 运行时 | DialogueFlow, Phase | OnEnable, TryBeginNpc, GetNpcLines, TryBeginRegion, AcquirePause, Update, BeginReading, ShowCurrentLine, Advance, OnSenseChanged, Cancel, Finish, OnDisable |
| [Assets/Scripts/World/DialogueLine.cs](../Assets/Scripts/World/DialogueLine.cs) | 35 | 运行时 | DialogueSpeaker, DialogueLine |  |
| [Assets/Scripts/World/DialogueTrigger.cs](../Assets/Scripts/World/DialogueTrigger.cs) | 116 | 运行时 | DialogueTrigger | Reset, Awake, OnTriggerEnter2D, OnTriggerStay2D, TrackAndTry, Update, TryBegin, IsActuallyOverlapping, OnTriggerExit2D, ClearOccupant, MarkCompleted, RestoreCompleted, OnDisable |
| [Assets/Scripts/World/DiamondVisual.cs](../Assets/Scripts/World/DiamondVisual.cs) | 94 | 运行时 | DiamondVisual | Configure, OnEnable, CreateLine, LateUpdate, OnDisable, Draw, Apply |
| [Assets/Scripts/World/Door.cs](../Assets/Scripts/World/Door.cs) | 80 | 运行时 | Door | Awake, OnEnable, SetSignal, FixedUpdate, UnlockPermanently, ApplyOpen, OnDisable |
| [Assets/Scripts/World/DualPlateCharge.cs](../Assets/Scripts/World/DualPlateCharge.cs) | 114 | 运行时 | DualPlateCharge | RestoreCompleted, Reset, Awake, OnEnable, OnDisable, OnPlateChanged, OnPlayerDied, FixedUpdate, OverlapsPlayer |
| [Assets/Scripts/World/Editor/ScentMarkerEditor.cs](../Assets/Scripts/World/Editor/ScentMarkerEditor.cs) | 46 | Editor | ScentMarkerEditor | OnInspectorGUI, OnSceneGUI |
| [Assets/Scripts/World/FirstRainHitHint.cs](../Assets/Scripts/World/FirstRainHitHint.cs) | 71 | 运行时 | FirstRainHitHint | OnEnable, OnRainDamage, Update, ClearPending, OnDisable |
| [Assets/Scripts/World/FourDirectionAnimator.cs](../Assets/Scripts/World/FourDirectionAnimator.cs) | 170 | 运行时 | FourDirectionAnimator | Reset, Awake, CacheReferences, Configure, OnEnable, PrepareAnimator, OnDisable, ResetMotion, FixedUpdate, ApplyParameters, OnValidate |
| [Assets/Scripts/World/GameSaveController.cs](../Assets/Scripts/World/GameSaveController.cs) | 139 | 运行时 | GameSaveController | Awake, OnEnable, OnDisable, OnSenseChanged, MarkDirty, OnGameplayStarted, LateUpdate, OnApplicationQuit, SaveToSlot, Report, Restore |
| [Assets/Scripts/World/Health.cs](../Assets/Scripts/World/Health.cs) | 67 | 运行时 | Health, DamageSource | Awake, Initialize, TryApplyDamage, Revive, TryEndLife |
| [Assets/Scripts/World/HearingNoiseArea.cs](../Assets/Scripts/World/HearingNoiseArea.cs) | 64 | 运行时 | HearingNoiseArea | GetCallGap, ResetRegistry, Reset, Awake, OnEnable, OnDisable, Overlaps, OnDrawGizmosSelected |
| [Assets/Scripts/World/LevelEnd.cs](../Assets/Scripts/World/LevelEnd.cs) | 53 | 运行时 | LevelEnd | Reset, Awake, OnTriggerEnter2D, OnDrawGizmosSelected |
| [Assets/Scripts/World/LevelFlow.cs](../Assets/Scripts/World/LevelFlow.cs) | 116 | 运行时 | LevelFlow, Phase | Awake, OnEnable, OnDisable, LateUpdate, OnContact, HandOverToGameplay, StartPlaying |
| [Assets/Scripts/World/LevelProjectileActivation.cs](../Assets/Scripts/World/LevelProjectileActivation.cs) | 102 | 运行时 | LevelProjectileActivation, LevelGroup | Awake, OnEnable, OnDisable, OnCheckpointChanged, Refresh, Apply, SetActive, Contains |
| [Assets/Scripts/World/MechanismSoundRelay.cs](../Assets/Scripts/World/MechanismSoundRelay.cs) | 35 | 运行时 | MechanismSoundRelay | Awake, OnEnable, OnDisable, OnChanged |
| [Assets/Scripts/World/NpcDialogueOverride.cs](../Assets/Scripts/World/NpcDialogueOverride.cs) | 11 | 运行时 | NpcDialogueOverride | TryGetDialogue |
| [Assets/Scripts/World/NpcSmellDialogue.cs](../Assets/Scripts/World/NpcSmellDialogue.cs) | 30 | 运行时 | NpcSmellDialogue | TryGetDialogue |
| [Assets/Scripts/World/PasswordTerminal.cs](../Assets/Scripts/World/PasswordTerminal.cs) | 54 | 运行时 | PasswordTerminal | ResetRegistry, OnEnable, OnDisable, GetDigit, StepDigit, IsInRange, TryUnlock, OnValidate, OnDrawGizmosSelected |
| [Assets/Scripts/World/PressurePlate.cs](../Assets/Scripts/World/PressurePlate.cs) | 43 | 运行时 | PressurePlate | Awake, FixedUpdate, OnDisable |
| [Assets/Scripts/World/PressurePlateWeather.cs](../Assets/Scripts/World/PressurePlateWeather.cs) | 29 | 运行时 | PressurePlateWeather | OnEnable, Update, Refresh |
| [Assets/Scripts/World/ProjectileEnvironmentCollision.cs](../Assets/Scripts/World/ProjectileEnvironmentCollision.cs) | 18 | 运行时 | ProjectileEnvironmentCollision |  |
| [Assets/Scripts/World/PropAppearance.cs](../Assets/Scripts/World/PropAppearance.cs) | 44 | 运行时 | PropAppearance | OnEnable, LateUpdate, Refresh, OnDisable |
| [Assets/Scripts/World/PushableBox.cs](../Assets/Scripts/World/PushableBox.cs) | 173 | 运行时 | PushableBox | ResetRegistry, Reset, Awake, OnEnable, OnDisable, TryPush, TryPushAwayFromObstacles, EscapeDirection, EscapeScore, FixedUpdate, GetPushClearance, StopPush |
| [Assets/Scripts/World/RectangularWrapArea.cs](../Assets/Scripts/World/RectangularWrapArea.cs) | 74 | 运行时 | RectangularWrapArea | Reset, Awake, OnEnable, FixedUpdate, OnDrawGizmosSelected |
| [Assets/Scripts/World/RegionalVisionMask.cs](../Assets/Scripts/World/RegionalVisionMask.cs) | 105 | 运行时 | RegionalVisionMask | Contains, Awake, LateUpdate, OnDisable, OnDestroy, OnDrawGizmosSelected |
| [Assets/Scripts/World/RespawnHint.cs](../Assets/Scripts/World/RespawnHint.cs) | 29 | 运行时 | RespawnHint | RegisterDeath |
| [Assets/Scripts/World/RespawnPointTrigger.cs](../Assets/Scripts/World/RespawnPointTrigger.cs) | 42 | 运行时 | RespawnPointTrigger | RestoreActivated, Reset, Awake, OnTriggerEnter2D |
| [Assets/Scripts/World/RespawnTransition.cs](../Assets/Scripts/World/RespawnTransition.cs) | 37 | 运行时 | RespawnTransition |  |
| [Assets/Scripts/World/SaveData.cs](../Assets/Scripts/World/SaveData.cs) | 28 | 运行时 | SaveData, SavedWorldObject |  |
| [Assets/Scripts/World/SaveIdentity.cs](../Assets/Scripts/World/SaveIdentity.cs) | 13 | 运行时 | SaveIdentity |  |
| [Assets/Scripts/World/SaveRepository.cs](../Assets/Scripts/World/SaveRepository.cs) | 82 | 运行时 | SaveRepository | FilePath, Exists, ValidSlot, TryRead, ReadFile, TryWrite |
| [Assets/Scripts/World/SaveSession.cs](../Assets/Scripts/World/SaveSession.cs) | 35 | 运行时 | SaveSession | Reset, SelectSlot, Launch, FinishLaunch, ReturnToTitle |
| [Assets/Scripts/World/ScentMarker.cs](../Assets/Scripts/World/ScentMarker.cs) | 78 | 运行时 | ScentMarker, Shape | GetPoint, ResetRegistry, OnEnable, OnDisable, ClosestPoint, InView, OnDrawGizmosSelected |
| [Assets/Scripts/World/ScentTrail.cs](../Assets/Scripts/World/ScentTrail.cs) | 40 | 运行时 | ScentTrail, Sample | Record, Update |
| [Assets/Scripts/World/ScreenTextTrigger.cs](../Assets/Scripts/World/ScreenTextTrigger.cs) | 43 | 运行时 | ScreenTextTrigger | Reset, Awake, OnTriggerEnter2D, OnTriggerExit2D, OnDisable |
| [Assets/Scripts/World/SensePickup.cs](../Assets/Scripts/World/SensePickup.cs) | 52 | 运行时 | SensePickup | RestoreCollected, OnTriggerEnter2D, OnTriggerStay2D, RestoreAfterCanceledUnlock, TryCollect |
| [Assets/Scripts/World/SenseUnlockFlow.cs](../Assets/Scripts/World/SenseUnlockFlow.cs) | 106 | 运行时 | SenseUnlockFlow | OnEnable, TryBegin, Commit, OnCompleted, RollBack, RestorePause, Abort, OnDisable |
| [Assets/Scripts/World/SingingNpc.cs](../Assets/Scripts/World/SingingNpc.cs) | 113 | 运行时 | SingingNpc | Awake, OnEnable, Update, OnDisable, BeginConversation, EndConversation, GetLine, GetDialogueLine, GetConversationLines |
| [Assets/Scripts/World/SoundEmitter.cs](../Assets/Scripts/World/SoundEmitter.cs) | 86 | 运行时 | SoundEmitter | EmitOnce, StartLoop, Stop, LateUpdate, EmitLoop, ResolveClip, SetLoopClip, OnDisable |
| [Assets/Scripts/World/SoundEvent.cs](../Assets/Scripts/World/SoundEvent.cs) | 32 | 运行时 | SoundEvent | IsAlive, At |
| [Assets/Scripts/World/SoundField.cs](../Assets/Scripts/World/SoundField.cs) | 45 | 运行时 | SoundField | Emit, MoveSource, Stop, Update, OnDisable |
| [Assets/Scripts/World/StarParticleField.cs](../Assets/Scripts/World/StarParticleField.cs) | 156 | 运行时 | StarParticleField | CreateTail, ReleaseTail, LateUpdate, GetOrCreate, Initialize, Emit, OnDestroy |
| [Assets/Scripts/World/StarProjectileVisual.cs](../Assets/Scripts/World/StarProjectileVisual.cs) | 138 | 运行时 | StarProjectileVisual | Awake, Begin, LateUpdate, EmitTrail, Dissolve, ReleaseTails, OnDisable |
| [Assets/Scripts/World/StarWeatherCenterHint.cs](../Assets/Scripts/World/StarWeatherCenterHint.cs) | 40 | 运行时 | StarWeatherCenterHint | Update, OnDisable |
| [Assets/Scripts/World/StoneAngelEncounterHint.cs](../Assets/Scripts/World/StoneAngelEncounterHint.cs) | 33 | 运行时 | StoneAngelEncounterHint | Update |
| [Assets/Scripts/World/WallContactPresenter.cs](../Assets/Scripts/World/WallContactPresenter.cs) | 122 | 运行时 | WallContactPresenter | Awake, OnEnable, OnContact, SetFeedbackAllowed, ReportContact, ClearContact, LateUpdate, UpdateDisplayContact, OnDisable |
| [Assets/Scripts/World/WallOutline.cs](../Assets/Scripts/World/WallOutline.cs) | 134 | 运行时 | WallOutline | RefreshPaths, WriteContactSpan, EdgeLength, PointOnEdge |
| [Assets/Scripts/World/WorldVisualGroup.cs](../Assets/Scripts/World/WorldVisualGroup.cs) | 37 | 运行时 | WorldVisualGroup | Register, Unregister, SetVisible |

## 构建场景中的直接组件

| 场景 | 组件 | 序列化数量 |
|---|---|---:|
| Assets/Scenes/EndingScene.unity | ActorMotor2D | 1 |
| Assets/Scenes/EndingScene.unity | DiamondVisual | 1 |
| Assets/Scenes/EndingScene.unity | EndingAudioDirector | 1 |
| Assets/Scenes/EndingScene.unity | EndingBarrage | 1 |
| Assets/Scenes/EndingScene.unity | EndingBattle | 1 |
| Assets/Scenes/EndingScene.unity | EndingBloodBorder | 1 |
| Assets/Scenes/EndingScene.unity | EndingContinueTextFlow | 1 |
| Assets/Scenes/EndingScene.unity | EndingView | 1 |
| Assets/Scenes/EndingScene.unity | Health | 1 |
| Assets/Scenes/EndingScene.unity | MobileContextActionButton | 1 |
| Assets/Scenes/EndingScene.unity | MobileControlsView | 1 |
| Assets/Scenes/EndingScene.unity | MobileJoystick | 1 |
| Assets/Scenes/EndingScene.unity | MusicManager | 1 |
| Assets/Scenes/EndingScene.unity | PlayerController | 1 |
| Assets/Scenes/EndingScene.unity | PlayerInputReader | 1 |
| Assets/Scenes/EndingScene.unity | ProjectileHitPresenter | 1 |
| Assets/Scenes/EndingScene.unity | ScreenTextPresenter | 1 |
| Assets/Scenes/EndingScene.unity | SenseController | 1 |
| Assets/Scenes/EndingScene.unity | SenseUnlockPresentation | 1 |
| Assets/Scenes/EndingScene.unity | SfxManager | 1 |
| Assets/Scenes/EndingScene.unity | SymbolStrokeReveal | 4 |
| Assets/Scenes/GameScenes.unity | ActorMotor2D | 23 |
| Assets/Scenes/GameScenes.unity | ActorOverlapArea | 10 |
| Assets/Scenes/GameScenes.unity | AmbientProjectileEmitter | 27 |
| Assets/Scenes/GameScenes.unity | AudioCueEndpoint | 76 |
| Assets/Scenes/GameScenes.unity | AudioSettingsPanel | 1 |
| Assets/Scenes/GameScenes.unity | AudioVolumeSource | 1 |
| Assets/Scenes/GameScenes.unity | CartoonCourtyardMechanismVisual | 4 |
| Assets/Scenes/GameScenes.unity | Chapter04EntranceComicSequence | 1 |
| Assets/Scenes/GameScenes.unity | ChargeAreaVisual | 1 |
| Assets/Scenes/GameScenes.unity | ChargeProgressPresenter | 1 |
| Assets/Scenes/GameScenes.unity | CheckpointTransitionPresenter | 1 |
| Assets/Scenes/GameScenes.unity | ContactAttack | 1 |
| Assets/Scenes/GameScenes.unity | CourtyardSunShafts | 1 |
| Assets/Scenes/GameScenes.unity | CourtyardSunlight | 1 |
| Assets/Scenes/GameScenes.unity | DarknessWatcher | 2 |
| Assets/Scenes/GameScenes.unity | DeathTextRelay | 1 |
| Assets/Scenes/GameScenes.unity | DialogueCameraSequence | 3 |
| Assets/Scenes/GameScenes.unity | DialogueFlow | 1 |
| Assets/Scenes/GameScenes.unity | DialogueTrigger | 19 |
| Assets/Scenes/GameScenes.unity | DiamondVisual | 5 |
| Assets/Scenes/GameScenes.unity | Door | 4 |
| Assets/Scenes/GameScenes.unity | DualPlateCharge | 1 |
| Assets/Scenes/GameScenes.unity | EndingEntrance | 1 |
| Assets/Scenes/GameScenes.unity | EnemyBrain | 25 |
| Assets/Scenes/GameScenes.unity | FactoryArrivalStory | 1 |
| Assets/Scenes/GameScenes.unity | FirstRainHitHint | 1 |
| Assets/Scenes/GameScenes.unity | FlightGuideVisual | 1 |
| Assets/Scenes/GameScenes.unity | FourDirectionAnimator | 22 |
| Assets/Scenes/GameScenes.unity | GameSaveController | 1 |
| Assets/Scenes/GameScenes.unity | GameplayAudioDirector | 1 |
| Assets/Scenes/GameScenes.unity | Health | 1 |
| Assets/Scenes/GameScenes.unity | HearingNoiseArea | 1 |
| Assets/Scenes/GameScenes.unity | HearingNoiseLoad | 1 |
| Assets/Scenes/GameScenes.unity | HearingNoisePresenter | 1 |
| Assets/Scenes/GameScenes.unity | HearingPresenter | 1 |
| Assets/Scenes/GameScenes.unity | HearingRiskAudioFeedback | 1 |
| Assets/Scenes/GameScenes.unity | HearingSensor | 1 |
| Assets/Scenes/GameScenes.unity | InteractionController | 1 |
| Assets/Scenes/GameScenes.unity | Level01ComicSequence | 1 |
| Assets/Scenes/GameScenes.unity | Level01VisionCgSequence | 1 |
| Assets/Scenes/GameScenes.unity | Level02HearingMonologue | 1 |
| Assets/Scenes/GameScenes.unity | Level02SnowEntranceSequence | 1 |
| Assets/Scenes/GameScenes.unity | Level02SnowOwlDialogueAudioFeedback | 1 |
| Assets/Scenes/GameScenes.unity | Level02SnowmanDialogue | 1 |
| Assets/Scenes/GameScenes.unity | Level03FallComicSequence | 1 |
| Assets/Scenes/GameScenes.unity | Level03FoxChant | 1 |
| Assets/Scenes/GameScenes.unity | Level03FoxPortraitFraming | 1 |
| Assets/Scenes/GameScenes.unity | Level03FoxStory | 1 |
| Assets/Scenes/GameScenes.unity | LevelEnd | 7 |
| Assets/Scenes/GameScenes.unity | LevelFlow | 1 |
| Assets/Scenes/GameScenes.unity | LevelProjectileActivation | 1 |
| Assets/Scenes/GameScenes.unity | MechanismSoundRelay | 10 |
| Assets/Scenes/GameScenes.unity | MobileContextActionButton | 1 |
| Assets/Scenes/GameScenes.unity | MobileControlsView | 1 |
| Assets/Scenes/GameScenes.unity | MobileJoystick | 1 |
| Assets/Scenes/GameScenes.unity | MusicManager | 1 |
| Assets/Scenes/GameScenes.unity | NpcDialogueAudioFeedback | 1 |
| Assets/Scenes/GameScenes.unity | NpcDialogueView | 1 |
| Assets/Scenes/GameScenes.unity | NpcSmellDialogue | 1 |
| Assets/Scenes/GameScenes.unity | OpeningPrelude | 1 |
| Assets/Scenes/GameScenes.unity | OpeningSequenceController | 1 |
| Assets/Scenes/GameScenes.unity | OpeningSuspendedDiamond | 1 |
| Assets/Scenes/GameScenes.unity | OpeningSymbolSequence | 1 |
| Assets/Scenes/GameScenes.unity | OpeningTextCues | 1 |
| Assets/Scenes/GameScenes.unity | PasswordAudioFeedback | 1 |
| Assets/Scenes/GameScenes.unity | PasswordDigitSlot | 4 |
| Assets/Scenes/GameScenes.unity | PasswordPanel | 1 |
| Assets/Scenes/GameScenes.unity | PauseMenuController | 1 |
| Assets/Scenes/GameScenes.unity | PlayerAppearance | 1 |
| Assets/Scenes/GameScenes.unity | PlayerCameraFollow | 1 |
| Assets/Scenes/GameScenes.unity | PlayerController | 1 |
| Assets/Scenes/GameScenes.unity | PlayerFootstepAudio | 1 |
| Assets/Scenes/GameScenes.unity | PlayerHealthPresenter | 1 |
| Assets/Scenes/GameScenes.unity | PlayerInputReader | 1 |
| Assets/Scenes/GameScenes.unity | PlayerRespawn | 1 |
| Assets/Scenes/GameScenes.unity | PlayerWalkAnimator | 1 |
| Assets/Scenes/GameScenes.unity | PressurePlate | 6 |
| Assets/Scenes/GameScenes.unity | PressurePlateWeather | 1 |
| Assets/Scenes/GameScenes.unity | ProjectileEmissionAudio | 1 |
| Assets/Scenes/GameScenes.unity | ProjectileEnvironmentCollision | 1 |
| Assets/Scenes/GameScenes.unity | ProjectileHitPresenter | 1 |
| Assets/Scenes/GameScenes.unity | PropAppearance | 21 |
| Assets/Scenes/GameScenes.unity | PushableBox | 3 |
| Assets/Scenes/GameScenes.unity | RegionalVisionMask | 1 |
| Assets/Scenes/GameScenes.unity | RespawnHint | 7 |
| Assets/Scenes/GameScenes.unity | RespawnPointTrigger | 1 |
| Assets/Scenes/GameScenes.unity | RespawnTransition | 7 |
| Assets/Scenes/GameScenes.unity | SaveIdentity | 38 |
| Assets/Scenes/GameScenes.unity | SaveMenuController | 1 |
| Assets/Scenes/GameScenes.unity | ScentMarker | 1 |
| Assets/Scenes/GameScenes.unity | ScentTrail | 1 |
| Assets/Scenes/GameScenes.unity | ScentTrailEmitter | 1 |
| Assets/Scenes/GameScenes.unity | ScreenTextCue | 6 |
| Assets/Scenes/GameScenes.unity | ScreenTextPresenter | 9 |
| Assets/Scenes/GameScenes.unity | SenseController | 1 |
| Assets/Scenes/GameScenes.unity | SensePickup | 4 |
| Assets/Scenes/GameScenes.unity | SenseToggleButton | 4 |
| Assets/Scenes/GameScenes.unity | SenseUnlockAudioFeedback | 1 |
| Assets/Scenes/GameScenes.unity | SenseUnlockFlow | 1 |
| Assets/Scenes/GameScenes.unity | SenseUnlockPresentation | 1 |
| Assets/Scenes/GameScenes.unity | SfxManager | 1 |
| Assets/Scenes/GameScenes.unity | SingingNpc | 5 |
| Assets/Scenes/GameScenes.unity | SingingNpcPromptView | 1 |
| Assets/Scenes/GameScenes.unity | SmellHintPresenter | 1 |
| Assets/Scenes/GameScenes.unity | SmellPresenter | 1 |
| Assets/Scenes/GameScenes.unity | SmellRevealAudio | 1 |
| Assets/Scenes/GameScenes.unity | SoundEmitter | 126 |
| Assets/Scenes/GameScenes.unity | SoundField | 1 |
| Assets/Scenes/GameScenes.unity | StarWeatherCenterHint | 1 |
| Assets/Scenes/GameScenes.unity | StoneAngelEncounterHint | 1 |
| Assets/Scenes/GameScenes.unity | SymbolStrokeReveal | 8 |
| Assets/Scenes/GameScenes.unity | TouchDamageReceiver | 1 |
| Assets/Scenes/GameScenes.unity | TouchInteractor | 1 |
| Assets/Scenes/GameScenes.unity | UiAudioFeedback | 13 |
| Assets/Scenes/GameScenes.unity | VisionPresenter | 1 |
| Assets/Scenes/GameScenes.unity | VisionSensor | 1 |
| Assets/Scenes/GameScenes.unity | WallContactPresenter | 1 |
| Assets/Scenes/GameScenes.unity | WallContactProbe | 1 |
| Assets/Scenes/GameScenes.unity | WallOutline | 26 |
| Assets/Scenes/GameScenes.unity | WatcherActivationAudio | 2 |
| Assets/Scenes/GameScenes.unity | WeatherAudioFeedback | 1 |
| Assets/Scenes/GameScenes.unity | WorldAudioRelay | 29 |
| Assets/Scenes/GameScenes.unity | WorldVisualGroup | 1 |
| Assets/Scenes/Start Scene.unity | AudioSettingsPanel | 1 |
| Assets/Scenes/Start Scene.unity | AudioVolumeSource | 1 |
| Assets/Scenes/Start Scene.unity | CreditsPanel | 1 |
| Assets/Scenes/Start Scene.unity | GameplayAudioDirector | 1 |
| Assets/Scenes/Start Scene.unity | MusicManager | 1 |
| Assets/Scenes/Start Scene.unity | SaveMenuController | 1 |
| Assets/Scenes/Start Scene.unity | SfxManager | 1 |
| Assets/Scenes/Start Scene.unity | UiAudioFeedback | 11 |

## 实际对象路径

| 资源 | 对象路径 | 组件 | local fileID | enabled |
|---|---|---|---|---:|
| Assets/Scenes/Start Scene.unity | UI | [AudioSettingsPanel](../Assets/Scripts/UI/AudioSettingsPanel.cs) | `4503977` | 1 |
| Assets/Scenes/Start Scene.unity | UI | [SaveMenuController](../Assets/Scripts/UI/SaveMenuController.cs) | `4503978` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Save Slots/Slot 2 | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `67314933` | 1 |
| Assets/Scenes/Start Scene.unity | UI/SettingPanel/Settings Close | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `181540122` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Save Slots/Slot 1 | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `209814312` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Save Slots/Slot 3 | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `224325354` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Panel/ContinueButton | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `289802664` | 1 |
| Assets/Scenes/Start Scene.unity | Presentation Audio/SFX | [SfxManager](../Assets/Scripts/Audio/SfxManager.cs) | `316631137` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Panel/SettingButton | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `388818021` | 1 |
| Assets/Scenes/Start Scene.unity | Background Music | [AudioVolumeSource](../Assets/Scripts/UI/AudioVolumeSource.cs) | `466337116` | 1 |
| Assets/Scenes/Start Scene.unity | Presentation Audio | [GameplayAudioDirector](../Assets/Scripts/Audio/GameplayAudioDirector.cs) | `766813380` | 1 |
| Assets/Scenes/Start Scene.unity | Presentation Audio/Music | [MusicManager](../Assets/Scripts/Audio/MusicManager.cs) | `1042755873` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Panel/StartButton | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1185493983` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Save Confirmation/Confirm | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1404501481` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Panel/ExitButton | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1463682018` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Save Confirmation/Cancel | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1481117121` | 1 |
| Assets/Scenes/Start Scene.unity | UI/Save Slots/Slots Close | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1926513077` | 1 |
| Assets/Scenes/Start Scene.unity | UI/CreditsController | [CreditsPanel](../Assets/Scripts/UI/CreditsPanel.cs) | `1071894480` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 L05_gate_closed | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `2366732` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn/Player Respawn Point | [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | `4753608` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn/Player Respawn Point | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `4753609` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn/Player Respawn Point | [RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs) | `4753610` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `6204509` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `8215818` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L05 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `16361862` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L05 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `16361863` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `36638824` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/40_Pickups 感官拾取/Touch Pickup | [DiamondVisual](../Assets/Scripts/World/DiamondVisual.cs) | `47812424` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/40_Pickups 感官拾取/Touch Pickup | [SensePickup](../Assets/Scripts/World/SensePickup.cs) | `47812425` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/40_Pickups 感官拾取/Touch Pickup | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `47812427` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text/OpeningStarted | [ScreenTextCue](../Assets/Scripts/UI/ScreenTextCue.cs) | `52883694` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Door/Clearance | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `58811236` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door/Visual/Level05 L05_gate_closed (3) | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `59143028` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Suspended Diamond/Flight Symbols - Vision Hearing Smell Touch/touch - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `66217366` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Sense Unlock Presentation/touch - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `86709123` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `98547662` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `127201498` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Start | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `139456273` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `149365340` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `156552737` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `158657583` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L02 第二关/70_Areas 区域与弹幕/Hearing Noise Area | [HearingNoiseArea](../Assets/Scripts/World/HearingNoiseArea.cs) | `162651219` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD | [NpcDialogueView](../Assets/Scripts/UI/NpcDialogueView.cs) | `163326028` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD | [PauseMenuController](../Assets/Scripts/UI/PauseMenuController.cs) | `163326029` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD | [AudioSettingsPanel](../Assets/Scripts/UI/AudioSettingsPanel.cs) | `163326030` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD | [SaveMenuController](../Assets/Scripts/UI/SaveMenuController.cs) | `163326031` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD | [SingingNpcPromptView](../Assets/Scripts/UI/SingingNpcPromptView.cs) | `163326032` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/SettingPanel/Settings Close | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `181540122` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 191565348> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `191565352` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 191565348> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `191565357` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `203140637` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `206380583` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `208117304` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Door/Clearance | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `218750643` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `219461670` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 221066307> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `221066309` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 221066307> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `221066311` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 221066307> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `221066314` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 221066307> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `221066315` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text/ReferenceFlightTime/FlightStarted | [ScreenTextCue](../Assets/Scripts/UI/ScreenTextCue.cs) | `229527513` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Sense Unlock Presentation | [SenseUnlockPresentation](../Assets/Scripts/UI/SenseUnlockPresentation.cs) | `229869746` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Sense Unlock Presentation | [SenseUnlockAudioFeedback](../Assets/Scripts/Audio/SenseUnlockAudioFeedback.cs) | `229869748` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `242236276` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `265903584` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L03 第三关/60_Transfers 出口与检查点/end4/Level End (1) | [LevelEnd](../Assets/Scripts/World/LevelEnd.cs) | `270821398` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate | [PressurePlate](../Assets/Scripts/World/PressurePlate.cs) | `273251069` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `273251071` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `273251073` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `273251074` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `280903653` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Save Confirmation/Confirm | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `283602098` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 288180530> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `288180534` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 288180530> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `288180539` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Door/Blocker | [ContactAttack](../Assets/Scripts/AI/ContactAttack.cs) | `288251221` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Save Slots/Slot 3 | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `290103671` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 291145041> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `291145043` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 291145041> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `291145045` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 291145041> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `291145049` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 291145041> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `291145050` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Mobile Controls 手机操作 | [MobileControlsView](../Assets/Scripts/UI/MobileControlsView.cs) | `299343830` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/Weather 雪/Band 02 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `302586288` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `310394193` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `316139184` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door/Visual/Level05 L05_gate_closed (1) | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `317666367` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `323488874` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Stop | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `331575856` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door/Visual/Level05 L05_gate_closed (1) | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `333618213` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Checkpoints 额外重生点/respawn (2)/Player Respawn Point | [RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs) | `334121950` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Password Panel/Frame/Digit 2 | [PasswordDigitSlot](../Assets/Scripts/UI/PasswordDigitSlot.cs) | `339571610` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `355723412` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/Weather 雪/Band 04 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `357984883` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn4/Player Respawn Point (2) | [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | `363961003` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn4/Player Respawn Point (2) | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `363961004` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn4/Player Respawn Point (2) | [RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs) | `363961005` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn4/Player Respawn Point (2) | [Chapter04EntranceComicSequence](../Assets/Scripts/Level04/Chapter04EntranceComicSequence.cs) | `880318040001` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/Weather 花瓣/Band 01 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `364514370` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L01_SixWatchersDialogue 六个身影独白/Camera Sequence 六怪镜头 | [DialogueCameraSequence](../Assets/Scripts/Opening/DialogueCameraSequence.cs) | `366604151` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Save Slots/Slot 2 | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `385669567` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door/Visual/Level05 L05_gate_closed (2) | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `390009763` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `391922131` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `409757012` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1981813620> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `424891686` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Sense Buttons/Vision Slot | [SenseToggleButton](../Assets/Scripts/UI/SenseToggleButton.cs) | `429438053` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Opening Prelude/Blackout/Diagnostics | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `436251274` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 440507522> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `440507527` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 440507522> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `440507529` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 440507522> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `440507532` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 440507522> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `440507533` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Rain 雨/Band 03 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `454066082` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Pause Panel/Save Button | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `457347520` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Audio - Charge Start | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `459157008` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 462423148> | [PushableBox](../Assets/Scripts/World/PushableBox.cs) | `462423149` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 462423148> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `462423152` | 1 |
| Assets/Scenes/GameScenes.unity | 90_Legacy 保留旧对象/Background Music | [AudioVolumeSource](../Assets/Scripts/UI/AudioVolumeSource.cs) | `466337116` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `467740880` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `467988633` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/Weather 雪/Band 06 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `488531600` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `514069988` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [PressurePlate](../Assets/Scripts/World/PressurePlate.cs) | `519287714` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `519287715` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `519287717` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `519287718` | 1 |
| Assets/Scenes/GameScenes.unity | Main Camera | [PlayerCameraFollow](../Assets/Scripts/Player/PlayerCameraFollow.cs) | `519420033` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/07_Central Covers 中央替换掩体/Central Pipe Cover 2 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `520791197` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn2/Player Respawn Point (2) | [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | `521232175` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn2/Player Respawn Point (2) | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `521232176` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn2/Player Respawn Point (2) | [RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs) | `521232177` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/L02/Camera Sequence 六怪镜头 | [DialogueCameraSequence](../Assets/Scripts/Opening/DialogueCameraSequence.cs) | `537969833` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/07_Central Covers 中央替换掩体/Central Pipe Cover 3 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `543612604` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `552619911` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/SFX | [SfxManager](../Assets/Scripts/Audio/SfxManager.cs) | `554293389` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Audio - Charge Complete | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `570769923` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Password Panel/Frame/Digit 4 | [PasswordDigitSlot](../Assets/Scripts/UI/PasswordDigitSlot.cs) | `575699229` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `578706216` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `579880849` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `589785326` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Stars 金色星芒/Band 03 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `603763581` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气 | [PressurePlateWeather](../Assets/Scripts/World/PressurePlateWeather.cs) | `605175946` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 606668518> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `606668520` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 606668518> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `606668522` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 606668518> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `606668525` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 606668518> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `606668526` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `612569133` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `619419431` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 623154007> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `623154009` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 623154007> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `623154011` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 623154007> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `623154015` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 623154007> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `623154016` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Snow 雪/Band 03 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `624779398` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate/Visual/Level05 L05_plate_off | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `635306180` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `635490181` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L03 第三关/60_Transfers 出口与检查点/end3 (1)/Level End (1) | [LevelEnd](../Assets/Scripts/World/LevelEnd.cs) | `639287598` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `673445093` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L04 第四关/60_Transfers 出口与检查点/end2 (1)/Level End (1) | [LevelEnd](../Assets/Scripts/World/LevelEnd.cs) | `674109128` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 680151819> | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `680151820` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 101897572> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `685472800` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 101897572> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `685472802` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 101897572> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `685472805` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 101897572> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `685472806` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `686127332` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡 | [WallContactPresenter](../Assets/Scripts/World/WallContactPresenter.cs) | `686127333` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door/Clearance | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `700197018` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `703014061` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `703014062` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate | [PressurePlate](../Assets/Scripts/World/PressurePlate.cs) | `703014063` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `703014064` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate | [CartoonCourtyardMechanismVisual](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs) | `703014066` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 624971765> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `704145798` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 624971765> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `704145800` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 624971765> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `704145803` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 624971765> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `704145804` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `725826569` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `740252583` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `755769017` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Suspended Diamond/Flight Symbols - Vision Hearing Smell Touch/hearing - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `771381322` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `788400979` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `792348195` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `797064800` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `807372705` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Sound Field | [SoundField](../Assets/Scripts/World/SoundField.cs) | `807942232` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [WallContactProbe](../Assets/Scripts/Player/WallContactProbe.cs) | `817159303` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `817159304` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [DiamondVisual](../Assets/Scripts/World/DiamondVisual.cs) | `817159305` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PlayerController](../Assets/Scripts/Player/PlayerController.cs) | `817159306` | 0 |
| Assets/Scenes/GameScenes.unity | Player | [SenseController](../Assets/Scripts/Senses/SenseController.cs) | `817159307` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PlayerInputReader](../Assets/Scripts/Player/PlayerInputReader.cs) | `817159308` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [VisionPresenter](../Assets/Scripts/Senses/VisionPresenter.cs) | `817159309` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PlayerAppearance](../Assets/Scripts/Player/PlayerAppearance.cs) | `817159313` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [VisionSensor](../Assets/Scripts/Senses/VisionSensor.cs) | `817159314` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [Health](../Assets/Scripts/World/Health.cs) | `817159315` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [InteractionController](../Assets/Scripts/Player/InteractionController.cs) | `817159316` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [HearingPresenter](../Assets/Scripts/Player/HearingPresenter.cs) | `817159317` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [HearingSensor](../Assets/Scripts/Senses/HearingSensor.cs) | `817159318` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PlayerHealthPresenter](../Assets/Scripts/Player/PlayerHealthPresenter.cs) | `817159319` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [TouchDamageReceiver](../Assets/Scripts/Player/TouchDamageReceiver.cs) | `817159320` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [TouchInteractor](../Assets/Scripts/Player/TouchInteractor.cs) | `817159321` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [HearingNoisePresenter](../Assets/Scripts/Player/HearingNoisePresenter.cs) | `817159322` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [HearingNoiseLoad](../Assets/Scripts/Player/HearingNoiseLoad.cs) | `817159323` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [SmellPresenter](../Assets/Scripts/Player/SmellPresenter.cs) | `817159324` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [ScentTrailEmitter](../Assets/Scripts/Player/ScentTrailEmitter.cs) | `817159325` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [SmellHintPresenter](../Assets/Scripts/UI/SmellHintPresenter.cs) | `817159326` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PasswordPanel](../Assets/Scripts/UI/PasswordPanel.cs) | `817159327` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [SenseUnlockFlow](../Assets/Scripts/World/SenseUnlockFlow.cs) | `817159328` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PlayerWalkAnimator](../Assets/Scripts/Player/PlayerWalkAnimator.cs) | `817159329` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PasswordAudioFeedback](../Assets/Scripts/Audio/PasswordAudioFeedback.cs) | `817159330` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn1/Player Respawn Point (1) | [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | `819465818` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn1/Player Respawn Point (1) | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `819465819` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn1/Player Respawn Point (1) | [RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs) | `819465820` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `821253585` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `821270170` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `856345057` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Start | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `870084519` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Move | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `877186573` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/10_Level01_SunlitCourtyard/Artwork Grid/Sunlit Courtyard Level 01/04 URP Sunlight | [CourtyardSunlight](../Assets/Scripts/World/CourtyardSunlight.cs) | `889168077` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L04 第四关/40_Pickups 感官拾取/Smell Pickup | [DiamondVisual](../Assets/Scripts/World/DiamondVisual.cs) | `898187224` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L04 第四关/40_Pickups 感官拾取/Smell Pickup | [SensePickup](../Assets/Scripts/World/SensePickup.cs) | `898187225` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L04 第四关/40_Pickups 感官拾取/Smell Pickup | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `898187228` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Suspended Diamond | [OpeningSuspendedDiamond](../Assets/Scripts/Opening/OpeningSuspendedDiamond.cs) | `900000003` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 153428030> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `906478191` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 153428030> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `906478193` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 153428030> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `906478196` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 153428030> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `906478197` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio | [HearingRiskAudioFeedback](../Assets/Scripts/Audio/HearingRiskAudioFeedback.cs) | `906990371` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio | [NpcDialogueAudioFeedback](../Assets/Scripts/Audio/NpcDialogueAudioFeedback.cs) | `906990372` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio | [GameplayAudioDirector](../Assets/Scripts/Audio/GameplayAudioDirector.cs) | `906990373` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 Stone Angel Visual | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `911669029` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate (1) | [PressurePlate](../Assets/Scripts/World/PressurePlate.cs) | `916881672` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate (1) | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `916881674` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate (1) | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `916881676` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate (1) | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `916881677` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `935471167` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text/Breaking | [ScreenTextCue](../Assets/Scripts/UI/ScreenTextCue.cs) | `945845192` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L03 第三关/60_Transfers 出口与检查点/end3 (2)/Level End (1) | [LevelEnd](../Assets/Scripts/World/LevelEnd.cs) | `947283458` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Suspended Diamond/Flight Guides | [FlightGuideVisual](../Assets/Scripts/Opening/FlightGuideVisual.cs) | `947402441` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `950546257` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `952208224` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `954092736` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Mobile Controls 手机操作/Safe Area 安全区/Context Action 交互或疾跑 | [MobileContextActionButton](../Assets/Scripts/UI/MobileContextActionButton.cs) | `967024412` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Stars 金色星芒/Band 01 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `969475297` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `974332589` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 385850248> | [PushableBox](../Assets/Scripts/World/PushableBox.cs) | `977056821` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 385850248> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `977056824` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `992528281` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Snow 雪/Band 01 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `992820169` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1008339204` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1013029887` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Stop | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1016240567` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Save Slots/Slots Close | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1048149148` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L03 第三关/60_Transfers 出口与检查点/end3/Level End (1) | [LevelEnd](../Assets/Scripts/World/LevelEnd.cs) | `1066397534` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1072063317` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L03 第三关/70_Areas 区域与弹幕/Weather 雪/Band 02 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1076180199` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L05/Camera Sequence 六怪镜头 | [DialogueCameraSequence](../Assets/Scripts/Opening/DialogueCameraSequence.cs) | `1087978567` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Move | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1092012316` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L01_SixWatchersDialogue 六个身影独白 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1113700323` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L01_SixWatchersDialogue 六个身影独白 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `1113700324` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L03 第三关/70_Areas 区域与弹幕/Weather 雪/Band 01 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1114536121` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Pause Button | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1116426472` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Death Black Screen 死亡黑场 | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `1123097265` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1124558971` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1127884871` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Door | [Door](../Assets/Scripts/World/Door.cs) | `1130495305` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Door | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `1130495306` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Door | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1130495307` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Door | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1130495308` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Door | [CartoonCourtyardMechanismVisual](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs) | `1130495309` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door/Visual/Level05 L05_gate_closed (2) | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1138447927` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 L05_console_blank | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1140626124` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Move | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1142883459` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Suspended Diamond/Flight Symbols - Vision Hearing Smell Touch | [OpeningSymbolSequence](../Assets/Scripts/Opening/OpeningSymbolSequence.cs) | `1149494403` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1151308597> | [PushableBox](../Assets/Scripts/World/PushableBox.cs) | `1151308598` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1151308597> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1151308601` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1151439216` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1153479188` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Sense Buttons/Hearing Slot | [SenseToggleButton](../Assets/Scripts/UI/SenseToggleButton.cs) | `1177695447` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Audio - Charge Release | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1190276922` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L01_ApproachLight 接近光点独白 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1197190591` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/L01_ApproachLight 接近光点独白 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `1197190592` | 0 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1215838033` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Rain 雨/Band 01 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1218257912` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1219542308` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/40_Pickups 感官拾取/Vision Pickup | [DiamondVisual](../Assets/Scripts/World/DiamondVisual.cs) | `1220566516` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/40_Pickups 感官拾取/Vision Pickup | [SensePickup](../Assets/Scripts/World/SensePickup.cs) | `1220566517` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/40_Pickups 感官拾取/Vision Pickup | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1220566519` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Pause Panel/Retry Button | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1221757290` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1221973286` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Player Scent Trail | [ScentTrail](../Assets/Scripts/World/ScentTrail.cs) | `1224948134` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door/Visual/Level05 L05_gate_closed | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1227331929` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Rain 雨/Band 02 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1227987976` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1238599812> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1238599814` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1238599812> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1238599816` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1238599812> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1238599819` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1238599812> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1238599820` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 L05_crate | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1244304982` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1259565460` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1264234943` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1270006349> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1270006354` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1270006349> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1270006356` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1270006349> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1270006359` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1270006349> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1270006360` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Checkpoints 额外重生点/respawn (1) | [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | `1280853455` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Checkpoints 额外重生点/respawn (1) | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1280853456` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Checkpoints 额外重生点/respawn (1) | [RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs) | `1280853457` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 L05_gate_closed (2) | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1289971875` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Password Panel/Frame/Digit 1 | [PasswordDigitSlot](../Assets/Scripts/UI/PasswordDigitSlot.cs) | `1293087426` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text/ReferenceFlightTime | [ScreenTextCue](../Assets/Scripts/UI/ScreenTextCue.cs) | `1293279479` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/Weather 花瓣/Band 06 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1295945731` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Projectile Hit Feedback 受击反馈 | [ProjectileHitPresenter](../Assets/Scripts/UI/ProjectileHitPresenter.cs) | `1298489834` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1306274399` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1312840901` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/Weather 花瓣/Band 02 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1322507555` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1323407583` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1328457854` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Stars 金色星芒/Band 02 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1343591787` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1354850377` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L04 第四关/Gain vision (1) | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1366710244` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L04 第四关/Gain vision (1) | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `1366710245` | 0 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1367819137` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1371391685> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1371391687` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1371391685> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1371391689` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1371391685> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1371391692` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1371391685> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1371391693` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 L05_crate | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1373858397` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1387381357` | 1 |
| Assets/Scenes/GameScenes.unity | World | [WorldVisualGroup](../Assets/Scripts/World/WorldVisualGroup.cs) | `1393229401` | 1 |
| Assets/Scenes/GameScenes.unity | World | [ProjectileEnvironmentCollision](../Assets/Scripts/World/ProjectileEnvironmentCollision.cs) | `1393229402` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1403479254` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door | [Door](../Assets/Scripts/World/Door.cs) | `1404689937` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1404689938` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `1404689939` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1404689940` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Pause Panel/Settings Button | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1408178695` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Snow 雪/Band 02 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1411606274` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Rain 雨/Band 04 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1413749073` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text | [OpeningTextCues](../Assets/Scripts/Opening/OpeningTextCues.cs) | `1414276845` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text | [DeathTextRelay](../Assets/Scripts/UI/DeathTextRelay.cs) | `1414276846` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `1414276847` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 854373737> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1415481330` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 854373737> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1415481338` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Sense Buttons/Smell Slot | [SenseToggleButton](../Assets/Scripts/UI/SenseToggleButton.cs) | `1421071567` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Suspended Diamond/Flight Symbols - Vision Hearing Smell Touch/vision - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1422779723` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Door/Visual/Level05 L05_gate_closed | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1428807551` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1431677736` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Sense Unlock Presentation/Unlock Text 解锁文字/Centered Gold Text 中央金色文字 | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `1432635887` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 822335808> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1437296633` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 822335808> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1437296635` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 822335808> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1437296638` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 822335808> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1437296639` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Start | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1448538929` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1461102301` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/Weather 雪/Band 01 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1464089129` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Music | [MusicManager](../Assets/Scripts/Audio/MusicManager.cs) | `1466244312` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1473024047` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1475656958` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/Weather 雪/Band 05 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1485021539` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1486331613> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1486331615` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1486331613> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1486331617` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1486331613> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1486331621` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1486331613> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1486331622` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Sense Unlock Presentation/smell - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1495029175` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow | [LevelFlow](../Assets/Scripts/World/LevelFlow.cs) | `1508458336` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow | [PlayerRespawn](../Assets/Scripts/Player/PlayerRespawn.cs) | `1508458338` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow | [GameSaveController](../Assets/Scripts/World/GameSaveController.cs) | `1508458339` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow | [LevelProjectileActivation](../Assets/Scripts/World/LevelProjectileActivation.cs) | `1508458340` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Snow 雪/Band 04 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1509890065` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Password Panel/Frame/Digit 3 | [PasswordDigitSlot](../Assets/Scripts/UI/PasswordDigitSlot.cs) | `1515979115` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Save Confirmation/Cancel | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1544061144` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn3/Player Respawn Point (2) | [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | `1557322337` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn3/Player Respawn Point (2) | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1557322338` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn3/Player Respawn Point (2) | [RespawnTransition](../Assets/Scripts/World/RespawnTransition.cs) | `1557322339` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Suspended Diamond/Flight Symbols - Vision Hearing Smell Touch/smell - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1559163002` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door/Clearance | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `1565830528` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1570457096` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1584516188> | [NpcSmellDialogue](../Assets/Scripts/World/NpcSmellDialogue.cs) | `1584516192` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door | [Door](../Assets/Scripts/World/Door.cs) | `1589286977` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1589286979` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `1589286980` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Door | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1589286981` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1589452800` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1594323605` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Level01 Vision CG | [Level01VisionCgSequence](../Assets/Scripts/Level01/Level01VisionCgSequence.cs) | `1621056950` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L03 第三关/70_Areas 区域与弹幕/Weather 雪/Band 03 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1627793826` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1630390326` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Mobile Controls 手机操作/Safe Area 安全区/Move Joystick 移动摇杆 | [MobileJoystick](../Assets/Scripts/UI/MobileJoystick.cs) | `1630572671` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Opening Prelude | [OpeningPrelude](../Assets/Scripts/Opening/OpeningPrelude.cs) | `1635956821` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1637856006> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1637856008` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1637856006> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1637856010` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1637856006> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1637856014` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1637856006> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1637856015` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text/Waiting | [ScreenTextCue](../Assets/Scripts/UI/ScreenTextCue.cs) | `1641463410` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 Stone Angel Visual | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1647004010` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L02 第二关/60_Transfers 出口与检查点/L02_CheckpointTrigger 更新重生点 | [RespawnPointTrigger](../Assets/Scripts/World/RespawnPointTrigger.cs) | `1663885022` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L02 第二关/60_Transfers 出口与检查点/L02_CheckpointTrigger 更新重生点 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1663885025` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1250385247> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1673676833` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1250385247> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1673676835` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1250385247> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1673676838` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1250385247> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1673676839` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_EndingEntrance 结局入口 | [EndingEntrance](../Assets/Scripts/Ending/EndingEntrance.cs) | `1687930566` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1688643285` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Dialogue Presentation 对话演出 | [DialogueFlow](../Assets/Scripts/World/DialogueFlow.cs) | `1703722153` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Sense Unlock Presentation/vision - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1704103676` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1716630943> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1716630945` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1716630943> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1716630947` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1716630943> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1716630950` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1716630943> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1716630951` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气/Stars 金色星芒/Band 04 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1717046569` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/L02 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1724093288` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/L02 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `1724093289` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Screen Text/GameplayStarted | [ScreenTextCue](../Assets/Scripts/UI/ScreenTextCue.cs) | `1728564496` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1737510611` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 723480094> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1752119690` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 723480094> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1752119692` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 723480094> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1752119695` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 723480094> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1752119696` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1752480243` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1755464597` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Pressure Plate (1)/Visual/Level05 L05_plate_off | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1772771931` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力/Audio - Charge Loop | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1774156955` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Box Stop | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1776401060` | 1 |
| Assets/Scenes/GameScenes.unity | World/Stone Angel Encounter 初见石天使 | [StoneAngelEncounterHint](../Assets/Scripts/World/StoneAngelEncounterHint.cs) | `1786549947` | 1 |
| Assets/Scenes/GameScenes.unity | World/Stone Angel Encounter 初见石天使 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1786549948` | 1 |
| Assets/Scenes/GameScenes.unity | World/Stone Angel Encounter 初见石天使 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `1786549949` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate (1) | [CartoonCourtyardMechanismVisual](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs) | `1794597823` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate (1) | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `1794597824` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate (1) | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1794597825` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate (1) | [PressurePlate](../Assets/Scripts/World/PressurePlate.cs) | `1794597826` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Pressure Plate (1) | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `1794597827` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Checkpoints 额外重生点/respawn (2) | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1803080277` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Checkpoints 额外重生点/respawn (2) | [RespawnHint](../Assets/Scripts/World/RespawnHint.cs) | `1803080278` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Checkpoint Transition 检查点过渡 | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `1805690236` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Checkpoint Transition 检查点过渡 | [CheckpointTransitionPresenter](../Assets/Scripts/UI/CheckpointTransitionPresenter.cs) | `1805690237` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1806211416` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1808117277` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/10_Level01_SunlitCourtyard/Artwork Grid/Sunlit Courtyard Level 01/90 Top Sun Shafts | [CourtyardSunShafts](../Assets/Scripts/World/CourtyardSunShafts.cs) | `1825454658` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1456475999> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `1841561950` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1456475999> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1841561952` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1456475999> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1841561955` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1456475999> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1841561956` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1846109189` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1849911541` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate/Visual/Level05 L05_plate_off | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1852455037` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1853773632` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Level01 Vision CG/CG Gold Text | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `1860749936` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1869169913` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1896801198` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1899095416` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1902652658` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 Stone Angel Visual | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1905258786` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Save Slots/Slot 1 | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `1905450746` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Level01 Vision CG | [Level01ComicSequence](../Assets/Scripts/Level01/Level01ComicSequence.cs) | `1907101701` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step C | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1908692429` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/07_Central Covers 中央替换掩体/Central Pipe Cover 1 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `1908721604` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Door | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `1910991870` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Door | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1910991871` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Door | [Door](../Assets/Scripts/World/Door.cs) | `1910991872` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/30_Mechanisms 机关/Pressure Plate and Door (1)/Door | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1910991873` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/60_Transfers 出口与检查点/end2/Level End (1) | [LevelEnd](../Assets/Scripts/World/LevelEnd.cs) | `1920853634` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [PressurePlate](../Assets/Scripts/World/PressurePlate.cs) | `1929561061` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `1929561062` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `1929561064` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1929561065` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L01 第一关/30_Mechanisms 机关/Pressure Plate and Door/Pressure Plate | [CartoonCourtyardMechanismVisual](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs) | `1929561066` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/60_Transfers 出口与检查点/end1/Level End | [LevelEnd](../Assets/Scripts/World/LevelEnd.cs) | `1930705792` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 L05_gate_closed (1) | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1935051831` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1945171623` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/40_Pickups 感官拾取/Hearing Pickup | [DiamondVisual](../Assets/Scripts/World/DiamondVisual.cs) | `1950951160` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/40_Pickups 感官拾取/Hearing Pickup | [SensePickup](../Assets/Scripts/World/SensePickup.cs) | `1950951161` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L02 第二关/40_Pickups 感官拾取/Hearing Pickup | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1950951163` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1951231271` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1953445677` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Sense Unlock Presentation/hearing - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1953855173` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Opening Prelude/Blackout/Narration | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `1956075087` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1969653139` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_EndingEntrance 结局入口/Checkpoint 结局前检查点 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `1973909054` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 L05_crate | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `1975304570` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1981813620> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1981813622` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1981813620> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `1981813626` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1981813620> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `1981813627` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `1986567822` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/Weather 花瓣/Band 03 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `2002056532` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2010588464> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `2010588466` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2010588464> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `2010588468` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2010588464> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `2010588471` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2010588464> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `2010588472` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `2026347806` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Sense Buttons/Touch Slot | [SenseToggleButton](../Assets/Scripts/UI/SenseToggleButton.cs) | `2034067523` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/First Rain Hit 首次雨滴受伤提示 | [FirstRainHitHint](../Assets/Scripts/World/FirstRainHitHint.cs) | `2049432317` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/First Rain Hit 首次雨滴受伤提示 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `2049432318` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/First Rain Hit 首次雨滴受伤提示 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `2049432319` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力 | [ChargeProgressPresenter](../Assets/Scripts/UI/ChargeProgressPresenter.cs) | `2053920871` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力 | [DualPlateCharge](../Assets/Scripts/World/DualPlateCharge.cs) | `2053920872` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `2053920875` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力 | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `2053920876` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_DualPlateCharge 双板触觉蓄力 | [ChargeAreaVisual](../Assets/Scripts/World/ChargeAreaVisual.cs) | `2053920877` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step B | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `2062497644` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Pause Panel/Continue Button | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `2066639449` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `2067064100` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2073174608> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `2073174610` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2073174608> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `2073174612` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2073174608> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `2073174615` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 2073174608> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `2073174616` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/Weather 花瓣/Band 04 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `2078176963` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Level05 Stone Angel Visual | [PropAppearance](../Assets/Scripts/World/PropAppearance.cs) | `2083384145` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/Weather 雪/Band 03 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `2085432001` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Game HUD/Pause Panel/Title Button | [UiAudioFeedback](../Assets/Scripts/Audio/UiAudioFeedback.cs) | `2086315073` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L01 第一关/70_Areas 区域与弹幕/Weather 花瓣/Band 05 发射带 | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `2091180755` | 1 |
| Assets/Scenes/GameScenes.unity | 10_Opening 开场演出/Opening Sequence | [OpeningSequenceController](../Assets/Scripts/Opening/OpeningSequenceController.cs) | `2108429246` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Step A | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `2128745408` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 0>/Audio - Notice | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `2135715696` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1765521960> | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `2137151754` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1765521960> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `2137151756` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1765521960> | [WorldAudioRelay](../Assets/Scripts/Audio/WorldAudioRelay.cs) | `2137151759` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1765521960> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `2137151760` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Dialogue Presentation 对话演出/Conversation Content 对话内容/NPC Portrait 右侧立绘 | [Level03FoxPortraitFraming](../Assets/Scripts/Level03/Level03FoxPortraitFraming.cs) | `880310180101` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [PlayerFootstepAudio](../Assets/Scripts/Audio/PlayerFootstepAudio.cs) | `88000000000000001` | 1 |
| Assets/Scenes/GameScenes.unity | Player | [SmellRevealAudio](../Assets/Scripts/Audio/SmellRevealAudio.cs) | `88000000000000002` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Weather Audio 天气反馈 | [WeatherAudioFeedback](../Assets/Scripts/Audio/WeatherAudioFeedback.cs) | `88000000000000005` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Projectile Audio 弹幕节流反馈 | [ProjectileEmissionAudio](../Assets/Scripts/Audio/ProjectileEmissionAudio.cs) | `88000000000000008` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1584516188> | [SingingNpc](../Assets/Scripts/World/SingingNpc.cs) | `88000000000000009` | 1 |
| Assets/Scenes/GameScenes.unity | None | [SingingNpc](../Assets/Scripts/World/SingingNpc.cs) | `88000000000000010` | 1 |
| Assets/Scenes/GameScenes.unity | None | [SingingNpc](../Assets/Scripts/World/SingingNpc.cs) | `88000000000000011` | 1 |
| Assets/Scenes/GameScenes.unity | None | [SingingNpc](../Assets/Scripts/World/SingingNpc.cs) | `88000000000000012` | 1 |
| Assets/Scenes/GameScenes.unity | None | [SingingNpc](../Assets/Scripts/World/SingingNpc.cs) | `88000000000000013` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1270006349> | [DarknessWatcher](../Assets/Scripts/AI/DarknessWatcher.cs) | `88000000000000014` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Stone Angel Activation 432942133 | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `88000000000000017` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Stone Angel Activation 432942133 | [WatcherActivationAudio](../Assets/Scripts/Audio/WatcherActivationAudio.cs) | `88000000000000018` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 440507522> | [DarknessWatcher](../Assets/Scripts/AI/DarknessWatcher.cs) | `88000000000000019` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Stone Angel Activation 603488690 | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `88000000000000022` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Stone Angel Activation 603488690 | [WatcherActivationAudio](../Assets/Scripts/Audio/WatcherActivationAudio.cs) | `88000000000000023` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/NEW_END_RELIEF 你好世界·释然备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000028` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/NEW_L04_THEME 旧海洋主题 · Level-4-theme | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000031` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/NEW_RAIN_CANDIDATE 旧编号·现已确认为标题同源 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000034` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/L01_VISION_ON_loop_file 阳光·初见世界循环备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000037` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/L01_VISION_OFF_loop_file 阳光·闭眼循环备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000040` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/L02_NORMAL_loop_file 雪地·听觉觉醒循环备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000043` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/L02_VISION_OFF_SMELL_ON_loop_file 地下雪原 · 闭眼辨味循环备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000046` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/DEATH_FRACTURE_ONESHOT 死亡·玻璃与电子碎裂 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000049` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FAIL_BULLET 弹幕致死·入场备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000052` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/UI_SENSE_SELECT 两行换项·旧方案停用 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000055` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/WEATHER_SHIFT_PETALS 天气进展·花瓣 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000058` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/PIPE_KNOCK_A 空心金属管敲击 · A | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000061` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/PIPE_KNOCK_B 空心金属管敲击 · B | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000064` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/PIPE_KNOCK_C 空心金属管敲击 · C | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000067` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/RADIO_ON 旧广播接通 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000070` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/RADIO_OFF 旧广播断开 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000073` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/RADIO_STATIC_LOOP 听觉危险 · 静噪底层 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000076` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SEA_ROOM_AIR_LOOP 旧海底气室空气 · 备用 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000079` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SEA_OUTSIDE_WATER_LOOP 旧海底窗外水声 · 备用 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000082` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/WORLD_WIND_LOOP 第一次听见 · 风 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000085` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/WORLD_CHIME_TICK 第一次听见 · 铃片轻碰 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000088` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/WORLD_DOOR_RATTLE 第一次听见 · 远门板轻晃 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000091` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SHADOW_SNORT 影兽短哼与鼻息 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000094` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FAINT_FLICKER_B 柔光闪现 · 更遥远 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000097` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/LIE_VEIL_A 低语质感 · A | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000100` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/LIE_VEIL_B 低语质感 · B | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000103` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/NPC_CORRIDOR_CUE 对话音色B·开始引子 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000106` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/ATTACK_PREPARE 攻击线索 · 蓄势 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000109` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/ATTACK_STRIKE 攻击线索 · 出手 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000112` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/ATTACK_WARNING 攻击线索 · 临界 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000115` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/DIRECTION_BEACON_MONO 方位线索 · 共鸣源 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000118` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/DIRECTION_DROP_MONO 方位线索 · 滴答源 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000121` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/BULLET_CANCEL 弹幕 · 取消锁定 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000124` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/BULLET_LOCK 弹幕 · 锁定 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000127` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/BULLET_PREVIEW_TICK 结局·听觉弹幕两拍预警 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000130` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SENSE_UNLOCK_SPIRIT 精神获得·旧方案停用 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000133` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SENSE_OFF 感官关闭·旧音色备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000136` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SENSE_ON 感官开启·旧音色备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000139` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/RAIN_HEAVY_LOOP 雨工厂 · 密雨层备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000142` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/RAIN_HIT 雨工厂 · 触雨短反馈 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000145` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SHADOW_CHASE_LOOP 影兽追击·不规则呼吸 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000148` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SHADOW_LAST_POSITION 影兽抵达旧位置·气息散去 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000151` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SHADOW_NOTICE 影兽发现·凝神吸息 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000154` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FAIL_RAIN 雨幕致死·旧入场备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000157` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FAIL_SHADOW 影兽致死·入场备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000160` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/RETRY_RESET 重试 · 重新凝聚 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000163` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/INNERWORLD_FALL 7.5 呜——唯呦坠落 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000166` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/INNERWORLD_RETURN 地下雪原 · 返回微光备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000169` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/UI_TAP_02 按钮·点击备选2 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000172` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/UI_TAP_03 按钮·点击备选3 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000175` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/UI_DOCK_CLOSE 侧栏收起 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000178` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/UI_UNLOCK 通用获得·备用 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000181` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/UI_RETRY 重试复位 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000184` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/EXISTING_NPC_SONG NPC·原歌声 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000187` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/EXISTING_HEARING_NOISE 原压迫声·听觉陷阱与暗视觉怪物共用 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000190` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/LIGHT_TOUCH 光点 · 触碰 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000193` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/LIGHT_BURST 视觉 · 世界展开 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000196` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/HEARTBEAT 生命 · 心跳备选 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000199` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/WATER_SPLASH_TINY 7.2 雨中微小啪嗒 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000202` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/BGM_L03_FOX_REUNION_CG 第三关·再次见狐狸CG | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000205` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/MUSIC_SNOW_OWL_PENDING 雪鸮·新曲用途待定 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000208` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/RAIN_ONSET_BUILD 雨声_两滴开始逐渐形成阴雨 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000211` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/ICE_CAVE_COLLAPSE 冰洞塌陷_碎裂落冰 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000214` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SENSE_COLLECT_GENERIC 感官收集_聚拢清晰 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000217` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/OPENING_CAGE_HEART_ONESHOT 开场牢笼_单次双心搏 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000220` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FOOTSTEP_STAIRS_DOWN 走路下台阶_单步_A | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000223` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FOOTSTEP_STAIRS_DOWN_B 走路下台阶_单步_B | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000226` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FOOTSTEP_STAIRS_DOWN_C 走路下台阶_单步_C | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000229` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FOOTSTEP_STAIRS_DOWN_D 走路下台阶_单步_D | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000232` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/BULLET_PASS 弹幕_掠过 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000235` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/ACID_BURN_CONTACT 强酸灼烧_接触短音 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000238` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/ACID_BURN_LOOP 强酸灼烧_持续嘶声_循环 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000241` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SNOW_OWL_DISTORTED_CALL 雪鸮失真叫声_A | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000244` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/SNOW_OWL_DISTORTED_CALL_B 雪鸮失真叫声_B | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000247` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/FOX_MALE_CHUCKLE_B 狐狸男声笑声_短笑 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000250` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Presentation Audio/Audio Event Slots 音频调用口（不自动播放）/CACKLE_THREE_PART 桀桀桀_三段干哑怪笑 | [AudioCueEndpoint](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | `88000000000000253` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/40_Level04_Ocean/Artwork Grid/L04_浅色地面 | [RegionalVisionMask](../Assets/Scripts/World/RegionalVisionMask.cs) | `88000000000009001` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/05_StoreRoom 左侧储藏室/17_TealPatina 青绿旧漆 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `2544135445361392026` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/05_StoreRoom 左侧储藏室/20_WetIndigo 雨湿蓝紫 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `2691869047035314075` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/01_NorthWest 北墙西侧/02_TealPatina 青绿旧漆 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `2938165851183656591` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/04_SouthEast 南墙东侧/14_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `3720875349398298842` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/04_SouthEast 南墙东侧/13_WetIndigo 雨湿蓝紫 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `3980644097076339302` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/05_StoreRoom 左侧储藏室/18_RustCopper 锈铜 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `4067900645987523168` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/02_NorthEast 北墙东侧/06_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `4600924072209302684` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/05_StoreRoom 左侧储藏室/16_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `5841990649752073562` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/06_TerminalRoom 终端室墙边/21_WetIndigo 雨湿蓝紫 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `6048354089623200995` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/03_SouthWest 南墙西侧/12_RustCopper 锈铜 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `6097918248562185022` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/02_NorthEast 北墙东侧/05_TealPatina 青绿旧漆 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `6700808387398992896` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/02_NorthEast 北墙东侧/07_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `6826291870476197155` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/03_SouthWest 南墙西侧/10_TealPatina 青绿旧漆 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `7250934417159142384` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/01_NorthWest 北墙西侧/04_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `7659418040495887461` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/04_SouthEast 南墙东侧/15_TealPatina 青绿旧漆 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `7849569350534034939` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/01_NorthWest 北墙西侧/01_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `7985913069312668322` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/03_SouthWest 南墙西侧/11_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `8030505119129193751` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/01_NorthWest 北墙西侧/03_WetIndigo 雨湿蓝紫 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `8294745943831961113` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/06_TerminalRoom 终端室墙边/22_TealPatina 青绿旧漆 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `8472035436737967356` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/02_NorthEast 北墙东侧/09_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `8762420730365281410` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/05_StoreRoom 左侧储藏室/19_ColdSteel 冷灰钢 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `8895854521604544169` | 1 |
| Assets/Scenes/GameScenes.unity | World/Integrated Presentation/50_Level05_StarNight/Rain Pipes 雨关钢管掩体/02_NorthEast 北墙东侧/08_RustCopper 锈铜 | [WallOutline](../Assets/Scripts/World/WallOutline.cs) | `9155909029824081941` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn1/Player Respawn Point (1) | [Level02SnowEntranceSequence](../Assets/Scripts/Level02/Level02SnowEntranceSequence.cs) | `9180202601` | 1 |
| Assets/Scenes/GameScenes.unity | 40_Independent 常驻区域/L05 第五关/30_Mechanisms 机关/L05_EndingEntrance 结局入口/Entrance Fade 结局入口淡出/Fade/Factory Departure 剧情过渡 | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `2068192463` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1584516188> | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `880310190010` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 880310190012> | [ScentMarker](../Assets/Scripts/World/ScentMarker.cs) | `880310190011` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_Fall1 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880310190103` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_Fall1 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190104` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_Fall2 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880310190113` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_Fall2 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190114` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_Fall3 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880310190123` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_Fall3 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190124` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_MetFox | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880310190133` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_MetFox | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190134` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_FoxFinalDialogue | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880310190143` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_FoxFinalDialogue | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190144` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_ScentClue | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880310190153` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_ScentClue | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190154` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_LastWarning | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880310190163` | 1 |
| Assets/Scenes/GameScenes.unity | World/Room Grid/ALL_碰撞墙_全关卡/Static Interactions 静态交互/L03 第三关/20_NPC 对话/Level03_FoxStoryRecords/Level03_Fox_LastWarning | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190164` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Checkpoints 额外重生点/respawn (2)/Player Respawn Point | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880310190004` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1584516188> | [Level03FoxStory](../Assets/Scripts/Level03/Level03FoxStory.cs) | `880310190001` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 1584516188> | [Level03FoxChant](../Assets/Scripts/Level03/Level03FoxChant.cs) | `880310190002` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn3/Player Respawn Point (2) | [Level03FallComicSequence](../Assets/Scripts/Level03/Level03FallComicSequence.cs) | `880310190003` | 1 |
| Assets/Scenes/GameScenes.unity | 50_UI 界面/Level03_FoxChantLyrics | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `880310190304` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L05 第五关/70_Areas 区域与弹幕/Weather 双板天气 | [StarWeatherCenterHint](../Assets/Scripts/World/StarWeatherCenterHint.cs) | `2147018102` | 1 |
| Assets/Scenes/GameScenes.unity | <prefab instance 880218020001> | [Level02SnowmanDialogue](../Assets/Scripts/Level02/Level02SnowmanDialogue.cs) | `880218020003` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records | [Level02HearingMonologue](../Assets/Scripts/Level02/Level02HearingMonologue.cs) | `880218020012` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Snowman Conversation 1 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880218020103` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Snowman Conversation 1 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880218020104` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Snowman Conversation 2 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880218020113` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Snowman Conversation 2 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880218020114` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Snowman Conversation 3 | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880218020123` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Snowman Conversation 3 | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880218020124` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Hearing Acquired | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880218020133` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/Level02 Story Records/Level02 Hearing Acquired | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `880218020134` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn4/Player Respawn Point (2) | [FactoryArrivalStory](../Assets/Scripts/Level04/FactoryArrivalStory.cs) | `880318040010` | 1 |
| Assets/Scenes/GameScenes.unity | 00_Systems 系统配置/Level Flow/respawn4/Player Respawn Point (2)/Factory Arrival Dialogue Token | [DialogueTrigger](../Assets/Scripts/World/DialogueTrigger.cs) | `880318040023` | 1 |
| Assets/Scenes/GameScenes.unity | World/20_Levels 关卡玩法/L02 第二关/70_Areas 区域与弹幕/L02 | [Level02SnowOwlDialogueAudioFeedback](../Assets/Scripts/Level02/Level02SnowOwlDialogueAudioFeedback.cs) | `881018230001` | 1 |
| Assets/Scenes/EndingScene.unity | 50_UI 结局界面/Narration 可配置打字机 | [ScreenTextPresenter](../Assets/Scripts/UI/ScreenTextPresenter.cs) | `88210783` | 1 |
| Assets/Scenes/EndingScene.unity | 60_Symbols 放弃符号倒放/smell - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `418640220` | 1 |
| Assets/Scenes/EndingScene.unity | 00_Flow 结局流程 | [EndingBattle](../Assets/Scripts/Ending/EndingBattle.cs) | `682360644` | 1 |
| Assets/Scenes/EndingScene.unity | 60_Symbols 放弃符号倒放/touch - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1157408412` | 1 |
| Assets/Scenes/EndingScene.unity | 40_Barrage 四感官弹幕 | [EndingBarrage](../Assets/Scripts/Ending/EndingBarrage.cs) | `1184278857` | 1 |
| Assets/Scenes/EndingScene.unity | 50_UI 结局界面 | [EndingView](../Assets/Scripts/Ending/EndingView.cs) | `1274092027` | 1 |
| Assets/Scenes/EndingScene.unity | 60_Symbols 放弃符号倒放 | [SenseUnlockPresentation](../Assets/Scripts/UI/SenseUnlockPresentation.cs) | `1403586675` | 1 |
| Assets/Scenes/EndingScene.unity | 10_Player 菱形玩家 | [PlayerController](../Assets/Scripts/Player/PlayerController.cs) | `1535431059` | 1 |
| Assets/Scenes/EndingScene.unity | 10_Player 菱形玩家 | [SenseController](../Assets/Scripts/Senses/SenseController.cs) | `1535431060` | 1 |
| Assets/Scenes/EndingScene.unity | 10_Player 菱形玩家 | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1535431061` | 1 |
| Assets/Scenes/EndingScene.unity | 10_Player 菱形玩家 | [PlayerInputReader](../Assets/Scripts/Player/PlayerInputReader.cs) | `1535431062` | 1 |
| Assets/Scenes/EndingScene.unity | 10_Player 菱形玩家 | [DiamondVisual](../Assets/Scripts/World/DiamondVisual.cs) | `1535431063` | 1 |
| Assets/Scenes/EndingScene.unity | 10_Player 菱形玩家 | [Health](../Assets/Scripts/World/Health.cs) | `1535431064` | 1 |
| Assets/Scenes/EndingScene.unity | 51_HitFeedback 受击反馈 | [ProjectileHitPresenter](../Assets/Scripts/UI/ProjectileHitPresenter.cs) | `1691883654` | 1 |
| Assets/Scenes/EndingScene.unity | 50_UI 结局界面/MenuOverlay 菜单遮罩/DeathPanel 继续或放弃/_abandon/Blood Edge 流血边缘 | [EndingBloodBorder](../Assets/Scripts/Ending/EndingBloodBorder.cs) | `1777381427` | 1 |
| Assets/Scenes/EndingScene.unity | 60_Symbols 放弃符号倒放/vision - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1835461443` | 1 |
| Assets/Scenes/EndingScene.unity | 60_Symbols 放弃符号倒放/hearing - Stroke Reveal | [SymbolStrokeReveal](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | `1981257579` | 1 |
| Assets/Scenes/EndingScene.unity | 50_UI 结局界面/MenuOverlay 菜单遮罩/DeathPanel 继续或放弃/_continue/Label | [EndingContinueTextFlow](../Assets/Scripts/Ending/EndingContinueTextFlow.cs) | `2087657977` | 1 |
| Assets/Scenes/EndingScene.unity | Presentation Audio 音乐与音效/Music 音乐 | [MusicManager](../Assets/Scripts/Audio/MusicManager.cs) | `88000000000000013` | 1 |
| Assets/Scenes/EndingScene.unity | Presentation Audio 音乐与音效/SFX 音效 | [SfxManager](../Assets/Scripts/Audio/SfxManager.cs) | `88000000000000014` | 1 |
| Assets/Scenes/EndingScene.unity | Presentation Audio 音乐与音效 | [EndingAudioDirector](../Assets/Scripts/Audio/EndingAudioDirector.cs) | `88000000000000015` | 1 |
| Assets/Scenes/EndingScene.unity | 50_UI 结局界面/Mobile Controls 手机操作 | [MobileControlsView](../Assets/Scripts/UI/MobileControlsView.cs) | `880318000002` | 1 |
| Assets/Scenes/EndingScene.unity | 50_UI 结局界面/Mobile Controls 手机操作/Safe Area 安全区/Context Action 交互或疾跑 | [MobileContextActionButton](../Assets/Scripts/UI/MobileContextActionButton.cs) | `880318000010` | 1 |
| Assets/Scenes/EndingScene.unity | 50_UI 结局界面/Mobile Controls 手机操作/Safe Area 安全区/Move Joystick 移动摇杆 | [MobileJoystick](../Assets/Scripts/UI/MobileJoystick.cs) | `880318000031` | 1 |
| Assets/Prefabs/Ending/BadEndingCG.prefab | BadEndingCG | [BadEndingCgSequence](../Assets/Scripts/Ending/BadEndingCgSequence.cs) | `6231657102769527379` | 1 |
| Assets/Prefabs/Ending/EndingProjectile.prefab | EndingProjectile | [EndingProjectile](../Assets/Scripts/Ending/EndingProjectile.cs) | `30818009372512986` | 1 |
| Assets/Prefabs/Ending/GoodEndingCG.prefab | GoodEndingCG | [GoodEndingCgSequence](../Assets/Scripts/Ending/GoodEndingCgSequence.cs) | `4583857015810342043` | 1 |
| Assets/Prefabs/Enemies/DarknessWatcher.prefab | DarknessWatcher/Darkness Watcher | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `7492033804746245784` | 1 |
| Assets/Prefabs/Enemies/DarknessWatcher.prefab | DarknessWatcher/Darkness Watcher | [VisionLink](../Assets/Scripts/Senses/VisionLink.cs) | `4748613512569777657` | 1 |
| Assets/Prefabs/Enemies/DarknessWatcher.prefab | DarknessWatcher/Darkness Watcher | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `4028903741262934136` | 1 |
| Assets/Prefabs/Enemies/DarknessWatcher.prefab | DarknessWatcher/Darkness Watcher | [DarknessWatcher](../Assets/Scripts/AI/DarknessWatcher.cs) | `4511129072755094898` | 1 |
| Assets/Prefabs/Enemies/DarknessWatcher.prefab | DarknessWatcher/Darkness Watcher | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `7406109165274369627` | 1 |
| Assets/Prefabs/Enemies/DarknessWatcher.prefab | DarknessWatcher/Darkness Watcher | [DarknessWatcherPresenter](../Assets/Scripts/AI/DarknessWatcherPresenter.cs) | `71953754953432647` | 1 |
| Assets/Prefabs/Enemies/PatrollingWatcher.prefab | <prefab instance 4795096427884534948> | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `219930727346333197` | 1 |
| Assets/Prefabs/Enemies/PatrollingWatcher.prefab | <prefab instance 4795096427884534948> | [PatrolRoute](../Assets/Scripts/AI/PatrolRoute.cs) | `2001627622389942751` | 1 |
| Assets/Prefabs/Enemies/PatrollingWatcher.prefab | <prefab instance 4795096427884534948> | [FourDirectionAnimator](../Assets/Scripts/World/FourDirectionAnimator.cs) | `5480344135328187279` | 1 |
| Assets/Prefabs/Enemies/Singing NPC.prefab | Singing NPC | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `4641764009440346148` | 1 |
| Assets/Prefabs/Enemies/Singing NPC.prefab | Singing NPC | [SingingNpc](../Assets/Scripts/World/SingingNpc.cs) | `6414117653277624180` | 1 |
| Assets/Prefabs/Enemies/Watcher.prefab | Watcher | [ActorMotor2D](../Assets/Scripts/World/ActorMotor2D.cs) | `1656330373098816882` | 1 |
| Assets/Prefabs/Enemies/Watcher.prefab | Watcher | [VisionLink](../Assets/Scripts/Senses/VisionLink.cs) | `3549462008512555881` | 1 |
| Assets/Prefabs/Enemies/Watcher.prefab | Watcher | [EnemyBrain](../Assets/Scripts/AI/EnemyBrain.cs) | `7211968450328675261` | 1 |
| Assets/Prefabs/Enemies/Watcher.prefab | Watcher | [ContactAttack](../Assets/Scripts/AI/ContactAttack.cs) | `3121439539479111495` | 1 |
| Assets/Prefabs/World/Ambient Projectile Area.prefab | Ambient Projectile Area | [AmbientProjectileEmitter](../Assets/Scripts/World/AmbientProjectileEmitter.cs) | `1476351128032981169` | 1 |
| Assets/Prefabs/World/AmbientProjectile.prefab | AmbientProjectile | [AmbientProjectileVisual](../Assets/Scripts/World/AmbientProjectileVisual.cs) | `3005470330888686390` | 1 |
| Assets/Prefabs/World/AmbientProjectile.prefab | AmbientProjectile | [AmbientProjectile](../Assets/Scripts/World/AmbientProjectile.cs) | `4252691968887023443` | 1 |
| Assets/Prefabs/World/Mechanisms/Door.prefab | Door/Clearance | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `7806383862820063313` | 1 |
| Assets/Prefabs/World/Mechanisms/Door.prefab | Door | [Door](../Assets/Scripts/World/Door.cs) | `5619430156237364957` | 1 |
| Assets/Prefabs/World/Mechanisms/Door.prefab | Door | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `2474430717280247938` | 1 |
| Assets/Prefabs/World/Mechanisms/Door.prefab | Door | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `4058403478783244823` | 1 |
| Assets/Prefabs/World/Mechanisms/Door.prefab | Door | [SaveIdentity](../Assets/Scripts/World/SaveIdentity.cs) | `4169090552377748365` | 1 |
| Assets/Prefabs/World/Mechanisms/Door.prefab | Door | [CartoonCourtyardMechanismVisual](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs) | `7553321965328924737` | 1 |
| Assets/Prefabs/World/Mechanisms/PressurePlate.prefab | PressurePlate | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `6731825473390995720` | 1 |
| Assets/Prefabs/World/Mechanisms/PressurePlate.prefab | PressurePlate | [PressurePlate](../Assets/Scripts/World/PressurePlate.cs) | `4601972975036700532` | 1 |
| Assets/Prefabs/World/Mechanisms/PressurePlate.prefab | PressurePlate | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `7435138946801591230` | 1 |
| Assets/Prefabs/World/Mechanisms/PressurePlate.prefab | PressurePlate | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `8628594491232123981` | 1 |
| Assets/Prefabs/World/Mechanisms/PressurePlate.prefab | PressurePlate | [CartoonCourtyardMechanismVisual](../Assets/Scripts/World/CartoonCourtyardMechanismVisual.cs) | `2931057299834010029` | 1 |
| Assets/Prefabs/World/PasswordDoor.prefab | PasswordDoor/Password Terminal | [PasswordTerminal](../Assets/Scripts/World/PasswordTerminal.cs) | `7929606014222398250` | 1 |
| Assets/Prefabs/World/PasswordDoor.prefab | PasswordDoor/Door | [Door](../Assets/Scripts/World/Door.cs) | `6555359430627727168` | 1 |
| Assets/Prefabs/World/PasswordDoor.prefab | PasswordDoor/Door | [SoundEmitter](../Assets/Scripts/World/SoundEmitter.cs) | `6495589647992737944` | 1 |
| Assets/Prefabs/World/PasswordDoor.prefab | PasswordDoor/Door | [MechanismSoundRelay](../Assets/Scripts/World/MechanismSoundRelay.cs) | `3973213715448338913` | 1 |
| Assets/Prefabs/World/PasswordDoor.prefab | PasswordDoor/Door/Clearance | [ActorOverlapArea](../Assets/Scripts/World/ActorOverlapArea.cs) | `7586911364244015064` | 1 |
| Assets/Prefabs/World/PushableBox.prefab | PushableBox | [PushableBox](../Assets/Scripts/World/PushableBox.cs) | `7399567915807253527` | 1 |
| Assets/Prefabs/World/RectangularWrapArea.prefab | RectangularWrapArea | [RectangularWrapArea](../Assets/Scripts/World/RectangularWrapArea.cs) | `6123214788743851152` | 1 |
| Assets/Prefabs/World/ScentPath.prefab | ScentPath | [ScentMarker](../Assets/Scripts/World/ScentMarker.cs) | `7023105737814042744` | 1 |
| Assets/Prefabs/World/ScentPoint.prefab | ScentPoint | [ScentMarker](../Assets/Scripts/World/ScentMarker.cs) | `712145837594003366` | 1 |
| Assets/Prefabs/World/Weatherpetal.prefab | Weatherpetal | [AmbientProjectileVisual](../Assets/Scripts/World/AmbientProjectileVisual.cs) | `3513668929032428825` | 1 |
| Assets/Prefabs/World/Weatherpetal.prefab | Weatherpetal | [AmbientProjectile](../Assets/Scripts/World/AmbientProjectile.cs) | `8179724738212363329` | 1 |
| Assets/Prefabs/World/Weatherrain.prefab | Weatherrain | [AmbientProjectileVisual](../Assets/Scripts/World/AmbientProjectileVisual.cs) | `882326899459152663` | 1 |
| Assets/Prefabs/World/Weatherrain.prefab | Weatherrain | [AmbientProjectile](../Assets/Scripts/World/AmbientProjectile.cs) | `443074845279828969` | 1 |
| Assets/Prefabs/World/Weathersnow.prefab | Weathersnow | [AmbientProjectileVisual](../Assets/Scripts/World/AmbientProjectileVisual.cs) | `8821769653681534047` | 1 |
| Assets/Prefabs/World/Weathersnow.prefab | Weathersnow | [AmbientProjectile](../Assets/Scripts/World/AmbientProjectile.cs) | `7483504604683843098` | 1 |
| Assets/Prefabs/World/Weatherstar.prefab | Weatherstar | [AmbientProjectileVisual](../Assets/Scripts/World/AmbientProjectileVisual.cs) | `3513668929032428825` | 1 |
| Assets/Prefabs/World/Weatherstar.prefab | Weatherstar | [AmbientProjectile](../Assets/Scripts/World/AmbientProjectile.cs) | `8179724738212363329` | 1 |
| Assets/Prefabs/World/Weatherstar.prefab | Weatherstar | [StarProjectileVisual](../Assets/Scripts/World/StarProjectileVisual.cs) | `619990233352117955` | 1 |
| Assets/Data/Level01/Level01CgTimeline.asset | Level01CgTimeline | [Level01CgTimeline](../Assets/Scripts/Level01/Level01CgTimeline.cs) | `11400000` | 1 |
| Assets/Audio/Libraries/MusicLibrary.asset | MusicLibrary | [MusicLibrary](../Assets/Scripts/Audio/MusicLibrary.cs) | `11400000` | 1 |
| Assets/Audio/Libraries/SfxLibrary.asset | SfxLibrary | [SfxLibrary](../Assets/Scripts/Audio/SfxLibrary.cs) | `11400000` | 1 |
