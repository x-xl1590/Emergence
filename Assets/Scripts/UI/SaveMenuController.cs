using System;
using System.Collections;
using Perception.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>标题和暂停共用三槽界面；只决定操作意图，文件读写交给存档模块。</summary>
    public sealed class SaveMenuController : MonoBehaviour
    {
        private enum Mode { Continue, Save }
        [SerializeField] private bool _isTitle;
        [SerializeField] private string _gameScene = "Assets/Scenes/GameScenes.unity";
        [SerializeField] private string _titleScene = "Assets/Scenes/Start Scene.unity";
        [SerializeField] private GameSaveController _saves;
        [SerializeField] private PauseMenuController _pause;
        [SerializeField] private AudioSettingsPanel _settings;
        [SerializeField] private GameObject _slotsRoot;
        [SerializeField] private TMP_Text _slotsTitle;
        [SerializeField] private Button[] _slotButtons = new Button[3];
        [SerializeField] private TMP_Text[] _slotLabels = new TMP_Text[3];
        [SerializeField] private GameObject _confirmationRoot;
        [SerializeField] private TMP_Text _confirmationText;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private Button _continueButton;
        private Mode _mode;
        private int _pendingSlot;
        private bool _busy, _returnAfterSave;
        private GameObject _titleNavigationRoot;

        /// <summary>只公开最上层可操作区域，导航不得落到其背后的标题或暂停按钮。</summary>
        public GameObject NavigationRoot
        {
            get
            {
                if (!isActiveAndEnabled || !CanUse) return null;
                if (_confirmationRoot != null && _confirmationRoot.activeInHierarchy) return _confirmationRoot;
                if (_settings != null && _settings.IsOpen) return _settings.NavigationRoot;
                if (_slotsRoot != null && _slotsRoot.activeInHierarchy) return _slotsRoot;
                return _isTitle ? _titleNavigationRoot : null;
            }
        }
        public bool IsTitle => _isTitle;
        public Selectable PreferredNavigationTarget
        {
            get
            {
                // 覆盖存档是不可逆操作，初始焦点始终放在取消。
                if (_confirmationRoot == null || !_confirmationRoot.activeInHierarchy) return null;
                foreach (var button in _confirmationRoot.GetComponentsInChildren<Button>())
                    for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                        if (button.onClick.GetPersistentMethodName(i) == nameof(CancelOverwrite)) return button;
                return null;
            }
        }

        private void Awake()
        {
            if (_isTitle && _continueButton != null)
            {
                var canvas = _continueButton.GetComponentInParent<Canvas>();
                _titleNavigationRoot = canvas != null ? canvas.gameObject :
                    (_continueButton.transform.parent != null ? _continueButton.transform.parent.gameObject : null);
            }
            ClosePanels();
        }
        private void OnEnable() { if (_saves != null) _saves.StatusChanged += ShowStatus; }
        private void OnDisable() { if (_saves != null) _saves.StatusChanged -= ShowStatus; }
        private void Start()
        {
            if (!_isTitle) return;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            // 入口始终显示；是否能够载入由三个槽位各自判断，避免标题布局出现空缺。
            if (_continueButton != null) _continueButton.gameObject.SetActive(true);
            ShowStatus(SaveSession.Notice ?? "");
            SaveSession.Notice = null;
        }
        private void Update()
        {
            if (_isTitle && Application.isFocused && Input.GetKeyDown(KeyCode.Escape)) HandleBack();
        }
        private bool CanUse => !_busy && (_isTitle || (_pause != null && _pause.IsOpen));
        public void NewGame()
        {
            if (!CanUse || !_isTitle) return;
            _busy = true;
            // 新游戏直接进入开场；清除上局槽位绑定，首次手动保存时再选择档位。
            StartCoroutine(LoadGame(0, null));
        }
        public void ContinueGame() { if (CanUse) OpenSlots(Mode.Continue); }
        public void SaveGame() { if (CanUse) { _returnAfterSave = false; OpenSlots(Mode.Save); } }
        public void OpenSettings() { if (CanUse) { ClosePanels(); _settings.Open(); } }
        public void ChooseSlot1() => ChooseSlot(1);
        public void ChooseSlot2() => ChooseSlot(2);
        public void ChooseSlot3() => ChooseSlot(3);

        private void OpenSlots(Mode mode)
        {
            _mode = mode;
            _settings.Close();
            _confirmationRoot.SetActive(false);
            _slotsRoot.SetActive(true);
            _slotsTitle.text = mode == Mode.Save ? "保存游戏 · 选择存档" : "继续游戏 · 选择存档";
            for (int slot = 1; slot <= 3; slot++)
            {
                bool valid = SaveRepository.Local.TryRead(slot, out var data, out string message);
                _slotButtons[slot - 1].interactable = mode != Mode.Continue || (valid && data.ScenePath == _gameScene);
                string detail = message;
                if (valid)
                {
                    DateTime.TryParse(data.SavedUtc, out var date);
                    detail = data.CheckpointName + "\n" + date.ToLocalTime().ToString("yyyy-MM-dd HH:mm") +
                        (string.IsNullOrEmpty(message) ? "" : " · " + message);
                }
                _slotLabels[slot - 1].text = "存档 " + slot + (SaveSession.Slot == slot && !_isTitle ? " · 当前" : "") + "\n" + detail;
            }
        }
        private void ChooseSlot(int slot)
        {
            if (!CanUse || !_slotsRoot.activeSelf || _confirmationRoot.activeSelf) return;
            _pendingSlot = slot;
            if (_mode != Mode.Continue && SaveRepository.Local.Exists(slot))
            {
                _confirmationText.text = "覆盖存档 " + slot + "？\n该槽位原有进度将被替换。";
                _confirmationRoot.SetActive(true);
                return;
            }
            ExecuteSelection();
        }
        public void ConfirmOverwrite()
        {
            if (CanUse && _confirmationRoot.activeSelf) ExecuteSelection();
        }
        public void CancelOverwrite() => _confirmationRoot.SetActive(false);
        private void ExecuteSelection()
        {
            if (_pendingSlot < 1 || _pendingSlot > 3) return;
            if (_mode == Mode.Save)
            {
                if (_saves == null || !_saves.SaveToSlot(_pendingSlot)) return;
                ClosePanels();
                if (_returnAfterSave) LoadTitle();
                return;
            }
            SaveData data = null;
            if (_mode == Mode.Continue && (!SaveRepository.Local.TryRead(_pendingSlot, out data, out string message) || data.ScenePath != _gameScene))
            { ShowStatus("无法读取该存档，或存档场景不匹配。"); return; }
            _busy = true;
            StartCoroutine(LoadGame(_pendingSlot, data));
        }
        private IEnumerator LoadGame(int slot, SaveData data)
        {
            ClosePanels();
            ShowStatus("载入中");
            // 先让标题反馈绘制一帧，再发起资源加载；_busy 拦截重复点击。
            yield return null;
            AsyncOperation loading;
            try { loading = SaveSession.Launch(slot, data, _gameScene); }
            catch (Exception error)
            {
                _busy = false;
                SaveSession.FinishLaunch();
                ShowStatus("载入失败");
                Debug.LogException(error);
                yield break;
            }
            if (loading == null)
            {
                _busy = false;
                SaveSession.FinishLaunch();
                ShowStatus("场景未配置");
                Debug.LogError("载入游戏时没有返回场景加载操作，请检查游戏场景配置。", this);
                yield break;
            }
            // 0.9 表示资源准备完成，最后一次场景激活仍由 Unity 主线程执行。
            loading.allowSceneActivation = false;
            while (loading.progress < 0.9f)
            {
                ShowStatus("载入 " + Mathf.FloorToInt(loading.progress / 0.9f * 100f) + "%");
                yield return null;
            }
            ShowStatus("进入中");
            yield return null;
            loading.allowSceneActivation = true;
        }
        public bool HandleBack()
        {
            if (_confirmationRoot.activeSelf) { CancelOverwrite(); return true; }
            if (_settings.IsOpen) { _settings.Close(); return true; }
            if (_slotsRoot.activeSelf) { ClosePanels(); _returnAfterSave = false; return true; }
            return false;
        }
        public void ClosePanels()
        {
            if (_slotsRoot != null) _slotsRoot.SetActive(false);
            if (_confirmationRoot != null) _confirmationRoot.SetActive(false);
            if (_settings != null) _settings.Close();
            _pendingSlot = 0;
        }
        public void ReturnToTitle()
        {
            if (!CanUse || _isTitle) return;
            if (SaveSession.Slot == 0) { _returnAfterSave = true; OpenSlots(Mode.Save); return; }
            if (_saves != null && _saves.SaveToSlot(SaveSession.Slot)) LoadTitle();
        }
        private void LoadTitle()
        {
            _busy = true;
            _pause.Resume();
            SaveSession.ReturnToTitle(_titleScene);
        }
        public void QuitGame()
        {
            if (!CanUse || !_isTitle) return;
            AudioPreferences.Flush();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        private void ShowStatus(string message) { if (_status != null) _status.text = message; }
    }
}
