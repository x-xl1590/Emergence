using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Perception.Audio;
using Perception.Flow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perception.EditorTools
{
    /// <summary>补齐已存在的正式场景音频接线。保留已加载场景内存，其他已知场景以 Additive 临时打开。</summary>
    [InitializeOnLoad]
    public static partial class AudioIntegrationSetup
    {
        public const string MainScenePath = "Assets/Scenes/PerceptionWatcher.unity";
        public const string ManifestPath = "Assets/Data/Audio/ImportManifest.json";
        public const string MusicLibraryPath = "Assets/Audio/Libraries/MusicLibrary.asset";
        public const string SfxLibraryPath = "Assets/Audio/Libraries/SfxLibrary.asset";
        public const string RequestFileName = "AudioIntegrationInstall.request.json";
        private const string ProcessingFileName = "AudioIntegrationInstall.processing.json";
        private const string ImportSettingsLabel = "PerceptionAudioImportDefaults20261012";
        private static bool _installing;
        private static double _nextPoll;
        private static bool _batchWaiting;
        private static double _batchDeadline;
        private static Scene _sceneOverride;

        [Serializable]
        private sealed class InstallRequest
        {
            public string backupDirectory;
            public string reportPath;
            public bool saveScene = true;
            public bool legacyOnly;
        }

        [Serializable]
        private sealed class ImportManifest
        {
            public ImportAsset[] assets;
            public ExistingAsset[] existingAssets;
            public MusicDefault[] musicDefaults;
        }

        [Serializable]
        private sealed class ImportAsset
        {
            public string id;
            public string kind;
            public string unityPath;
            public bool loop;
            public float gain = 1f;
            public int priority = 128;
            public float minimumInterval = -1f;
        }

        [Serializable]
        private sealed class ExistingAsset
        {
            public string id;
            public string unityPath;
        }

        [Serializable]
        private sealed class MusicDefault
        {
            public string id;
            public string[] assetIds;
            public bool loop;
        }

        [Serializable]
        private sealed class InstallReport
        {
            public string timestamp;
            public bool success;
            public string scene;
            public string sceneBackup;
            public string backupDirectory;
            public bool saved;
            public int manifestMusicCount;
            public int manifestSfxCount;
            public int existingSfxCount;
            public int importedCount;
            public int importSettingsConfigured;
            public int musicLibraryCount;
            public int sfxLibraryCount;
            public bool managerReferencesValid;
            public int musicCuesAdded;
            public int sfxCuesAdded;
            public int musicCuesPreserved;
            public int sfxCuesPreserved;
            public string musicLibrary;
            public string sfxLibrary;
            public string managerObject;
            public string error;
            public bool wasAlreadyLoaded;
            public bool openedByInstaller;
            public bool closedByInstaller;
        }

        [Serializable]
        private sealed class AggregateInstallReport
        {
            public string timestamp;
            public bool success;
            public string backupDirectory;
            public string originalActiveScene;
            public string restoredActiveScene;
            public bool saveSceneRequested;
            public int sceneCount;
            public int importedCount;
            public int manifestMusicCount;
            public int manifestSfxCount;
            public int existingSfxCount;
            public int musicLibraryCount;
            public int sfxLibraryCount;
            public bool managerReferencesValid;
            public string[] installedScenes;
            public string[] failedScenes;
            public InstallReport[] sceneReports;
        }

        private sealed class SceneInstallationFailedException : Exception
        {
            public SceneInstallationFailedException(string message) : base(message) { }
        }

        static AudioIntegrationSetup()
        {
            EditorApplication.update += PollRequest;
        }

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static void PollRequest()
        {
            if (_installing || _batchWaiting || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5d;
            string requestPath = Path.Combine(ProjectRoot, RequestFileName);
            string processingPath = Path.Combine(ProjectRoot, ProcessingFileName);
            if (!File.Exists(requestPath) || File.Exists(processingPath)) return;
            _installing = true;
            InstallRequest request = null;
            try
            {
                // 先认领请求。即便安装抛错或发生域重载，也不会每帧重复修改场景。
                File.Move(requestPath, processingPath);
                request = ReadRequest(processingPath);
                InstallAllKnownScenes(request);
                FinishRequest(processingPath, "done");
            }
            catch (Exception exception)
            {
                WriteFailure(request, exception);
                FinishRequest(processingPath, "failed");
                Debug.LogException(exception);
            }
            finally { _installing = false; }
        }

        [MenuItem("Perception/音频/安装或补齐音频管理器")]
        public static void Install()
        {
            if (_installing) throw new InvalidOperationException("音频接入正在进行。");
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请等待 Unity 编译、导入或播放结束后再安装音频。");
            _installing = true;
            InstallRequest request = null;
            string processingPath = Path.Combine(ProjectRoot, ProcessingFileName);
            string requestPath = Path.Combine(ProjectRoot, RequestFileName);
            bool claimed = false;
            try
            {
                if (File.Exists(processingPath)) throw new InvalidOperationException("已有 .processing 音频请求；请先检查上次接入结果。");
                if (File.Exists(requestPath))
                {
                    File.Move(requestPath, processingPath);
                    claimed = true;
                    request = ReadRequest(processingPath);
                }
                else request = new InstallRequest();
                InstallAllKnownScenes(request);
                if (claimed) FinishRequest(processingPath, "done");
            }
            catch (Exception exception)
            {
                WriteFailure(request, exception);
                if (claimed) FinishRequest(processingPath, "failed");
                Debug.LogException(exception);
                throw;
            }
            finally { _installing = false; }
        }

        /// <summary>命令行冷导入后等待 Editor 空闲再安装；调用时不要加 -quit。</summary>
        public static void InstallBatch()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("InstallBatch 仅供 Unity 批处理；交互编辑器请使用 Install 菜单。");
            if (_batchWaiting) return;
            _batchWaiting = true;
            _batchDeadline = EditorApplication.timeSinceStartup + 60d;
            EditorApplication.update -= RunBatchWhenReady;
            EditorApplication.update += RunBatchWhenReady;
        }

        private static void RunBatchWhenReady()
        {
            if (!_batchWaiting) return;
            if (EditorApplication.timeSinceStartup >= _batchDeadline)
            {
                _batchWaiting = false;
                EditorApplication.update -= RunBatchWhenReady;
                var exception = new TimeoutException("音频批处理入口启动后等待 Unity 空闲超过 60 秒；未执行安装。");
                WriteFailure(null, exception);
                Debug.LogException(exception);
                EditorApplication.Exit(1);
                return;
            }
            if (_installing || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            _batchWaiting = false;
            EditorApplication.update -= RunBatchWhenReady;
            try
            {
                Install();
                EditorApplication.Exit(0);
            }
            catch (Exception)
            {
                // Install 已写入详细失败报告；这里只保证无 -quit 的批处理正确退出。
                EditorApplication.Exit(1);
            }
        }

        private static InstallRequest ReadRequest(string path)
        {
            var request = new InstallRequest();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(path, Encoding.UTF8), request);
            return request;
        }

        private static void FinishRequest(string processingPath, string status)
        {
            if (!File.Exists(processingPath)) return;
            string destination = Path.Combine(ProjectRoot, "AudioIntegrationInstall." + status + "." + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".json");
            File.Move(processingPath, destination);
        }

        private static void InstallAllKnownScenes(InstallRequest request)
        {
            request = request ?? new InstallRequest();
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string backupDirectory = string.IsNullOrWhiteSpace(request.backupDirectory)
                ? Path.Combine(ProjectRoot, "AudioIntegrationBackups", stamp) : Path.GetFullPath(request.backupDirectory);
            string reportPath = string.IsNullOrWhiteSpace(request.reportPath)
                ? Path.Combine(backupDirectory, "AudioIntegrationReport.json") : Path.GetFullPath(request.reportPath);
            var paths = new List<string>();
            AddKnownScenePath(paths, MainScenePath);
            if (!request.legacyOnly)
                for (int i = 0; i < GameSceneCatalog.Count; i++) AddKnownScenePath(paths, GameSceneCatalog.GetAt(i).Path);
            if (paths.Count == 0) throw new InvalidOperationException("未找到可安装的已知游戏场景。");
            // 在打开或修改任何场景前，先确认共享资源全部完成导入。
            var manifest = ReadManifest();
            ValidateClips(manifest);
            Directory.CreateDirectory(backupDirectory);
            Scene originalActive = SceneManager.GetActiveScene();
            var reports = new List<InstallReport>();
            var installed = new List<string>();
            var failed = new List<string>();
            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    string path = paths[i];
                    Scene scene = FindLoadedScene(path);
                    bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
                    string name = Path.GetFileNameWithoutExtension(path);
                    string sceneBackupDirectory = Path.Combine(backupDirectory, i.ToString("00") + "_" + name);
                    string sceneReportPath = Path.Combine(sceneBackupDirectory, "AudioIntegrationSceneReport.json");
                    InstallReport report = null;
                    try
                    {
                        if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                        if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("无法加载已知场景：" + path);
                        SceneManager.SetActiveScene(scene);
                        _sceneOverride = scene;
                        report = InstallCore(new InstallRequest
                        {
                            backupDirectory = sceneBackupDirectory,
                            reportPath = sceneReportPath,
                            // 临时打开的场景必须保存再关闭；原来已打开的场景尊重请求是否保存。
                            saveScene = request.saveScene || !alreadyLoaded,
                        });
                        report.wasAlreadyLoaded = alreadyLoaded;
                        report.openedByInstaller = !alreadyLoaded;
                        if (!alreadyLoaded)
                        {
                            report.closedByInstaller = EditorSceneManager.CloseScene(scene, true);
                            if (!report.closedByInstaller) throw new InvalidOperationException("音频安装成功但无法关闭临时打开的场景：" + path);
                        }
                        installed.Add(path);
                    }
                    catch (Exception exception)
                    {
                        report = report ?? new InstallReport
                        {
                            timestamp = DateTime.Now.ToString("o"), scene = path,
                            backupDirectory = sceneBackupDirectory,
                            musicLibrary = MusicLibraryPath, sfxLibrary = SfxLibraryPath,
                            managerObject = "Audio Manager",
                        };
                        report.success = false;
                        report.error = exception.ToString();
                        report.wasAlreadyLoaded = alreadyLoaded;
                        report.openedByInstaller = !alreadyLoaded;
                        failed.Add(path);
                        // 失败后不丢弃已修改的内存；尚未改动的临时场景可以安全关闭。
                        if (!alreadyLoaded && scene.IsValid() && scene.isLoaded && !scene.isDirty)
                            report.closedByInstaller = EditorSceneManager.CloseScene(scene, true);
                        Debug.LogError("AUDIO_SCENE_INSTALL_FAILED scene=" + path + "\n" + exception);
                    }
                    finally { _sceneOverride = default(Scene); }
                    reports.Add(report);
                    WriteJson(sceneReportPath, report);
                }
            }
            finally
            {
                _sceneOverride = default(Scene);
                if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
            }

            var aggregate = new AggregateInstallReport
            {
                timestamp = DateTime.Now.ToString("o"), success = failed.Count == 0,
                backupDirectory = backupDirectory, saveSceneRequested = request.saveScene,
                originalActiveScene = originalActive.IsValid() ? originalActive.path : string.Empty,
                restoredActiveScene = SceneManager.GetActiveScene().path,
                sceneCount = reports.Count, importedCount = manifest.assets.Length,
                existingSfxCount = manifest.existingAssets == null ? 0 : manifest.existingAssets.Length,
                installedScenes = installed.ToArray(), failedScenes = failed.ToArray(), sceneReports = reports.ToArray(),
                managerReferencesValid = failed.Count == 0,
            };
            foreach (var entry in manifest.assets)
                if (string.Equals(entry.kind, "Music", StringComparison.Ordinal)) aggregate.manifestMusicCount++;
                else aggregate.manifestSfxCount++;
            var musicLibrary = AssetDatabase.LoadAssetAtPath<MusicLibrary>(MusicLibraryPath);
            var sfxLibrary = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxLibraryPath);
            aggregate.musicLibraryCount = musicLibrary == null ? 0 : musicLibrary.Cues.Count;
            aggregate.sfxLibraryCount = sfxLibrary == null ? 0 : sfxLibrary.Cues.Count;
            foreach (var report in reports) aggregate.managerReferencesValid &= report.managerReferencesValid;
            WriteJson(reportPath, aggregate);
            Debug.Log("AUDIO_ALL_KNOWN_SCENES_INSTALLED success=" + aggregate.success + " scenes=" + aggregate.sceneCount +
                " imported=" + aggregate.importedCount + " music=" + aggregate.musicLibraryCount + " sfx=" + aggregate.sfxLibraryCount +
                " restored=" + aggregate.restoredActiveScene + " report=" + reportPath);
            if (!aggregate.success)
                throw new SceneInstallationFailedException("部分已知场景音频接入失败；各场景内存与独立备份已保留，详见聚合报告：" + reportPath);
        }

        private static void AddKnownScenePath(List<string> paths, string path)
        {
            if (!string.IsNullOrEmpty(path) && !paths.Contains(path) && File.Exists(Path.Combine(ProjectRoot, path))) paths.Add(path);
        }

        private static Scene FindLoadedScene(string path)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.path == path) return scene;
            }
            return default(Scene);
        }

        private static InstallReport InstallCore(InstallRequest request)
        {
            request = request ?? new InstallRequest();
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string backupDirectory = string.IsNullOrWhiteSpace(request.backupDirectory)
                ? Path.Combine(ProjectRoot, "AudioIntegrationBackups", stamp)
                : Path.GetFullPath(request.backupDirectory);
            string reportPath = string.IsNullOrWhiteSpace(request.reportPath)
                ? Path.Combine(backupDirectory, "AudioIntegrationReport.json")
                : Path.GetFullPath(request.reportPath);
            var manifest = ReadManifest();
            var clips = ValidateClips(manifest);
            var scene = FindMainScene();

            Directory.CreateDirectory(backupDirectory);
            string sceneBackup = Path.Combine(backupDirectory, scene.name + "_before_audio_" + stamp + ".unity");
            // asCopy 保留当前主场景的路径和内存内容；从不先打开磁盘旧版覆盖用户修改。
            if (!EditorSceneManager.SaveScene(scene, sceneBackup, true))
                throw new IOException("音频接入前的内存场景备份失败，未执行接入。");
            BackupAsset(MusicLibraryPath, backupDirectory);
            BackupAsset(SfxLibraryPath, backupDirectory);
            BackupAsset(scene.path + ".meta", backupDirectory);

            var report = new InstallReport
            {
                timestamp = DateTime.Now.ToString("o"), scene = scene.path,
                sceneBackup = sceneBackup, backupDirectory = backupDirectory,
                musicLibrary = MusicLibraryPath, sfxLibrary = SfxLibraryPath,
                managerObject = "Audio Manager",
            };
            report.importedCount = manifest.assets.Length;
            report.importSettingsConfigured = ConfigureImporters(manifest, backupDirectory);
            var musicLibrary = LoadOrCreateLibrary<MusicLibrary>(MusicLibraryPath);
            var sfxLibrary = LoadOrCreateLibrary<SfxLibrary>(SfxLibraryPath);
            var musicLoopDefaults = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var entry in manifest.musicDefaults ?? Array.Empty<MusicDefault>())
                foreach (string id in entry.assetIds ?? Array.Empty<string>()) musicLoopDefaults[id] = entry.loop;
            musicLoopDefaults["NEW_DEATH_BGM"] = true;

            foreach (var entry in manifest.assets)
            {
                bool isMusic = string.Equals(entry.kind, "Music", StringComparison.Ordinal);
                if (isMusic) report.manifestMusicCount++; else report.manifestSfxCount++;
                bool loop = isMusic && musicLoopDefaults.TryGetValue(entry.id, out bool preferredLoop) ? preferredLoop : entry.loop;
                bool added = AddCueIfMissing(isMusic ? (Object)musicLibrary : sfxLibrary, entry.id, clips[entry.id],
                    loop, Mathf.Clamp01(entry.gain), entry.priority, entry.minimumInterval);
                if (isMusic) { if (added) report.musicCuesAdded++; else report.musicCuesPreserved++; }
                else { if (added) report.sfxCuesAdded++; else report.sfxCuesPreserved++; }
            }
            foreach (var entry in manifest.existingAssets ?? Array.Empty<ExistingAsset>())
            {
                report.existingSfxCount++;
                bool loop = entry.id == "EXISTING_NPC_SONG" || entry.id == "EXISTING_HEARING_NOISE";
                bool added = AddCueIfMissing(sfxLibrary, entry.id, clips[entry.id], loop, 1f, 128);
                if (added) report.sfxCuesAdded++; else report.sfxCuesPreserved++;
            }
            AssetDatabase.SaveAssets();
            report.musicLibraryCount = musicLibrary.Cues.Count;
            report.sfxLibraryCount = sfxLibrary.Cues.Count;

            GameObject root = GetOrCreateRoot(scene, "Audio Manager");
            GameObject musicObject = GetOrCreateChild(root.transform, "Music");
            GameObject sfxObject = GetOrCreateChild(root.transform, "SFX");
            var music = GetOrAdd<MusicManager>(musicObject);
            var sfx = GetOrAdd<SfxManager>(sfxObject);
            ConfigureMusicManager(music, musicLibrary);
            SetReferenceIfMissing(sfx, "_library", sfxLibrary);
            ConfigureGameplay(scene, music, sfx, musicLibrary, sfxLibrary);
            ConfigureRequirements(scene, music, sfx, sfxLibrary);
            var musicConfiguration = new SerializedObject(music);
            var primary = musicConfiguration.FindProperty("_primarySource").objectReferenceValue;
            var secondary = musicConfiguration.FindProperty("_secondarySource").objectReferenceValue;
            report.managerReferencesValid = music.Library != null && sfx.Library != null &&
                primary != null && secondary != null && primary != secondary;
            if (!report.managerReferencesValid) throw new InvalidOperationException("音乐/音效管理器的显式资源引用校验失败。");
            EditorSceneManager.MarkSceneDirty(scene);
            if (request.saveScene && !EditorSceneManager.SaveScene(scene))
                throw new IOException("音频接入已保留在当前场景内存中，但保存主场景失败。备份位于 " + sceneBackup);
            report.saved = request.saveScene;
            report.success = true;
            WriteJson(reportPath, report);
            Debug.Log("AUDIO_INTEGRATION_INSTALLED music=" + report.manifestMusicCount + " sfx=" + report.manifestSfxCount +
                " existing=" + report.existingSfxCount + " saved=" + report.saved + " report=" + reportPath);
            return report;
        }

        private static ImportManifest ReadManifest()
        {
            string path = Path.Combine(ProjectRoot, ManifestPath);
            if (!File.Exists(path)) throw new FileNotFoundException("音频清单尚未复制到工程。", path);
            var manifest = JsonUtility.FromJson<ImportManifest>(File.ReadAllText(path, Encoding.UTF8));
            if (manifest == null || manifest.assets == null || manifest.assets.Length == 0)
                throw new InvalidOperationException("音频清单 assets 为空，未执行接入。");
            return manifest;
        }

        private static Dictionary<string, AudioClip> ValidateClips(ImportManifest manifest)
        {
            var clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
            foreach (var entry in manifest.assets)
                ValidateClip(entry.id, entry.unityPath, clips);
            foreach (var entry in manifest.existingAssets ?? Array.Empty<ExistingAsset>())
                ValidateClip(entry.id, entry.unityPath, clips);
            return clips;
        }

        private static void ValidateClip(string id, string path, IDictionary<string, AudioClip> clips)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException("无效音频 ID 或资源路径：" + id + " / " + path);
            if (clips.ContainsKey(id)) throw new InvalidOperationException("音频清单编号重复：" + id);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) throw new InvalidOperationException("音频尚未完成导入或引用无效：" + id + " / " + path);
            clips.Add(id, clip);
        }

        private static Scene FindMainScene()
        {
            if (_sceneOverride.IsValid() && _sceneOverride.isLoaded) return _sceneOverride;
            bool hasOtherContent = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var loaded = SceneManager.GetSceneAt(i);
                if (loaded.isLoaded && loaded.path == MainScenePath) return loaded;
                if (loaded.isLoaded && (!string.IsNullOrEmpty(loaded.path) || loaded.isDirty)) hasOtherContent = true;
            }
            // 批处理通常从空场景启动；只在没有其他已保存或未保存内容时打开已知主场景。
            if (Application.isBatchMode && !hasOtherContent)
                return EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            throw new InvalidOperationException("请先打开主场景 PerceptionWatcher；安装器不会切换未知场景或覆盖当前未保存内容。");
        }

        private static int ConfigureImporters(ImportManifest manifest, string backupDirectory)
        {
            int changed = 0;
            foreach (var entry in manifest.assets)
            {
                var importer = AssetImporter.GetAtPath(entry.unityPath) as AudioImporter;
                if (importer == null) throw new InvalidOperationException("资源没有 AudioImporter：" + entry.unityPath);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(entry.unityPath);
                var labels = new List<string>(AssetDatabase.GetLabels(clip));
                // 首次接入设置合理默认；后续用户在 Unity 调过导入参数后不被安装器重置。
                if (labels.Contains(ImportSettingsLabel)) continue;
                string metaPath = Path.Combine(ProjectRoot, entry.unityPath + ".meta");
                string metaBackupDirectory = Path.Combine(backupDirectory, "ImportSettings");
                Directory.CreateDirectory(metaBackupDirectory);
                string metaBackup = Path.Combine(metaBackupDirectory, entry.id + ".meta");
                if (File.Exists(metaPath) && !File.Exists(metaBackup)) File.Copy(metaPath, metaBackup, false);
                var settings = importer.defaultSampleSettings;
                bool isMusic = string.Equals(entry.kind, "Music", StringComparison.Ordinal);
                settings.loadType = isMusic && clip.length > 20f ? AudioClipLoadType.Streaming :
                    (!isMusic && clip.length > 10f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad);
                // 保留原采样率策略、压缩格式及声道；空间声像由现有 HearingPresenter 处理。
                importer.defaultSampleSettings = settings;
                labels.Add(ImportSettingsLabel);
                AssetDatabase.SetLabels(clip, labels.ToArray());
                importer.SaveAndReimport();
                changed++;
            }
            return changed;
        }

        private static T LoadOrCreateLibrary<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("库路径已被其他类型资源占用：" + path);
            EnsureAssetDirectory(Path.GetDirectoryName(path).Replace('\\', '/'));
            var library = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(library, path);
            return library;
        }

        private static void EnsureAssetDirectory(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureAssetDirectory(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static bool AddCueIfMissing(Object library, string id, AudioClip clip, bool loop, float volume, int priority, float minimumInterval = -1f)
        {
            var serialized = new SerializedObject(library);
            var cues = serialized.FindProperty("_cues");
            for (int i = 0; i < cues.arraySize; i++)
                if (cues.GetArrayElementAtIndex(i).FindPropertyRelative("_id").stringValue == id) return false;
            int index = cues.arraySize;
            cues.InsertArrayElementAtIndex(index);
            var cue = cues.GetArrayElementAtIndex(index);
            // Unity 插入序列化数组可能复制上一项；每个新 cue 的所有字段都明确初始化。
            cue.FindPropertyRelative("_id").stringValue = id;
            cue.FindPropertyRelative("_clip").objectReferenceValue = clip;
            cue.FindPropertyRelative("_volume").floatValue = volume;
            cue.FindPropertyRelative("_loop").boolValue = loop;
            cue.FindPropertyRelative("_startSeconds").floatValue = 0f;
            cue.FindPropertyRelative("_endSeconds").floatValue = 0f;
            cue.FindPropertyRelative("_minimumInterval").floatValue = minimumInterval >= 0f ? minimumInterval :
                id.StartsWith("NPC_TEXT_", StringComparison.Ordinal) ? 0.12f : 0f;
            cue.FindPropertyRelative("_priority").intValue = Mathf.Clamp(priority, 0, 256);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            return true;
        }

        private static GameObject GetOrCreateRoot(Scene scene, string name)
        {
            GameObject found = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != name) continue;
                if (found != null) throw new InvalidOperationException("主场景已有多个 " + name + "，请先消除歧义。");
                found = root;
            }
            if (found != null) return found;
            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            Undo.RegisterCreatedObjectUndo(created, "创建音频管理器");
            return created;
        }

        private static GameObject GetOrCreateChild(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found != null) return found.gameObject;
            var child = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(child, "创建音频声部");
            child.transform.SetParent(parent, false);
            return child;
        }

        private static T GetOrAdd<T>(GameObject owner) where T : Component
            => owner.GetComponent<T>() ?? Undo.AddComponent<T>(owner);

        private static void ConfigureMusicManager(MusicManager manager, MusicLibrary library)
        {
            // 不跨创建/Undo 操作持有 SerializedProperty；这些操作可能令之前的序列化快照失效。
            var before = new SerializedObject(manager);
            var primary = before.FindProperty("_primarySource").objectReferenceValue as AudioSource;
            var secondary = before.FindProperty("_secondarySource").objectReferenceValue as AudioSource;
            if (primary == null) primary = CreateMusicSource(manager.transform, "Primary", null);
            if (secondary == null || secondary == primary)
                secondary = CreateMusicSource(manager.transform, "Secondary", primary);
            Debug.Log("AUDIO_INSTALL_MUSIC_SOURCES primary=" + DescribeAudioObject(primary) +
                " secondary=" + DescribeAudioObject(secondary) + " manager=" + DescribeAudioObject(manager));
            if (primary == null || secondary == null)
                throw new InvalidOperationException("音乐 AudioSource 创建后为空。primary=" + DescribeAudioObject(primary) +
                    " secondary=" + DescribeAudioObject(secondary));
            if (primary == secondary || primary.GetInstanceID() == secondary.GetInstanceID())
                throw new InvalidOperationException("音乐 Primary 与 Secondary 仍引用同一个 AudioSource。primary=" +
                    DescribeAudioObject(primary) + " secondary=" + DescribeAudioObject(secondary));
            primary.playOnAwake = false;
            secondary.playOnAwake = false;
            primary.spatialBlend = secondary.spatialBlend = 0f;
            primary.dopplerLevel = secondary.dopplerLevel = 0f;
            var serialized = new SerializedObject(manager);
            serialized.Update();
            serialized.FindProperty("_primarySource").objectReferenceValue = primary;
            serialized.FindProperty("_secondarySource").objectReferenceValue = secondary;
            var libraryProperty = serialized.FindProperty("_library");
            if (libraryProperty.objectReferenceValue == null) libraryProperty.objectReferenceValue = library;
            if (Application.isBatchMode) serialized.ApplyModifiedPropertiesWithoutUndo();
            else serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(primary);
            EditorUtility.SetDirty(secondary);
            EditorUtility.SetDirty(manager);

            var after = new SerializedObject(manager);
            var savedPrimary = after.FindProperty("_primarySource").objectReferenceValue as AudioSource;
            var savedSecondary = after.FindProperty("_secondarySource").objectReferenceValue as AudioSource;
            if (savedPrimary == null || savedSecondary == null || savedPrimary == savedSecondary)
                throw new InvalidOperationException("音乐声部创建成功但序列化接线校验失败。primary=" +
                    DescribeAudioObject(savedPrimary) + " secondary=" + DescribeAudioObject(savedSecondary));
        }

        private static AudioSource CreateMusicSource(Transform parent, string name, AudioSource excluded)
        {
            Transform child = parent.Find(name);
            if (child != null && excluded != null && child.gameObject == excluded.gameObject) child = null;
            if (child == null)
            {
                string uniqueName = GameObjectUtility.GetUniqueNameForSibling(parent, name);
                var created = new GameObject(uniqueName);
                created.transform.SetParent(parent, false);
                if (!Application.isBatchMode) Undo.RegisterCreatedObjectUndo(created, "创建音乐声部");
                child = created.transform;
            }
            var source = child.GetComponent<AudioSource>();
            if (source == null)
                source = Application.isBatchMode ? child.gameObject.AddComponent<AudioSource>() : Undo.AddComponent<AudioSource>(child.gameObject);
            // 部分 Editor API 返回值失效时仍以对象上实际组件为准，不缓存失效的返回代理。
            if (source == null) source = child.GetComponent<AudioSource>();
            if (source == null)
            {
                var names = new List<string>();
                foreach (var component in child.GetComponents<Component>()) names.Add(component == null ? "Missing" : component.GetType().FullName);
                throw new InvalidOperationException("无法为音乐子对象添加 AudioSource。child=" + DescribeAudioObject(child.gameObject) +
                    " components=" + string.Join(",", names.ToArray()));
            }
            return source;
        }

        private static string DescribeAudioObject(Object value)
        {
            if (ReferenceEquals(value, null)) return "managed-null";
            if (value == null) return "native-null(type=" + value.GetType().FullName + ")";
            var component = value as Component;
            string hierarchy = component != null ? component.transform.name : value.name;
            if (component != null)
                for (Transform parent = component.transform.parent; parent != null; parent = parent.parent) hierarchy = parent.name + "/" + hierarchy;
            return value.GetType().Name + "#" + value.GetInstanceID() + "@" + hierarchy;
        }

        private static void SetReference(Object owner, string field, Object value)
        {
            var serialized = new SerializedObject(owner);
            var property = serialized.FindProperty(field);
            if (property == null) throw new InvalidOperationException(owner.name + " 缺少字段 " + field);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
        }

        private static void SetReferenceIfMissing(Object owner, string field, Object value)
        {
            var serialized = new SerializedObject(owner);
            var property = serialized.FindProperty(field);
            if (property == null) throw new InvalidOperationException(owner.name + " 缺少字段 " + field);
            if (property.objectReferenceValue != null) return;
            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
        }

        private static void BackupAsset(string assetPath, string backupDirectory)
        {
            string absolute = Path.Combine(ProjectRoot, assetPath);
            if (!File.Exists(absolute)) return;
            string destination = Path.Combine(backupDirectory, Path.GetFileName(assetPath));
            // 同一请求目录重跑也保留之前的备份，不覆盖它。
            if (File.Exists(destination)) destination = Path.Combine(backupDirectory, DateTime.Now.ToString("HHmmss_fff") + "_" + Path.GetFileName(assetPath));
            File.Copy(absolute, destination, false);
            if (File.Exists(absolute + ".meta")) File.Copy(absolute + ".meta", destination + ".meta", false);
        }

        private static void WriteJson<T>(string path, T report)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(path, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
        }

        private static void WriteFailure(InstallRequest request, Exception exception)
        {
            // 已写好的逐场景聚合报告包含完整失败详情，不能被外层通用失败报告覆盖。
            if (exception is SceneInstallationFailedException) return;
            try
            {
                string directory = request != null && !string.IsNullOrWhiteSpace(request.backupDirectory)
                    ? Path.GetFullPath(request.backupDirectory) : Path.Combine(ProjectRoot, "AudioIntegrationBackups");
                string path = request != null && !string.IsNullOrWhiteSpace(request.reportPath)
                    ? Path.GetFullPath(request.reportPath) : Path.Combine(directory, "AudioIntegrationFailure_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".json");
                WriteJson(path, new InstallReport { timestamp = DateTime.Now.ToString("o"), scene = MainScenePath, success = false, error = exception.ToString() });
            }
            catch (Exception reportException) { Debug.LogWarning("无法写入音频接入失败报告：" + reportException.Message); }
        }

        // 另一份 partial 文件只负责把场景实际玩法事件接到上述独立管理器。
        static partial void ConfigureGameplay(Scene scene, MusicManager music, SfxManager sfx, MusicLibrary musicLibrary, SfxLibrary sfxLibrary);
    }
}
