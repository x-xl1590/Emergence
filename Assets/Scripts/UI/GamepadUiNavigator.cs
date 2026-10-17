using System.Collections.Generic;
using Perception.Ending;
using Perception.Player;
using Perception.Starfield.Valdi;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Perception.UI
{
    /// <summary>旧输入系统的手柄菜单桥：只操作当前最上层 UGUI，不接管游玩移动和感官规则。</summary>
    [DefaultExecutionOrder(-250)]
    [DisallowMultipleComponent]
    public sealed class GamepadUiNavigator : MonoBehaviour
    {
        private struct Scope
        {
            public GameObject Root;
            public PasswordPanel Password;
            public SaveMenuController Save;
            public EndingView Ending;
            public ValdiGame Valdi;
            public CreditsPanel Credits;
            public int Version;
        }

        private static GamepadUiNavigator _instance;
        private readonly List<Selectable> _controls = new List<Selectable>(24);
        private readonly List<ValdiGame> _valdi = new List<ValdiGame>();
        private SaveMenuController[] _saveMenus;
        private PauseMenuController[] _pauseMenus;
        private PasswordPanel[] _passwords;
        private EndingView[] _endings;
        private CreditsPanel[] _credits;
        private EventSystem _eventSystem;
        private Scope _scope;
        private GameObject _ownedSelection;
        private int _scopeStamp;
        private int _focusedDigit;
        private int _suppressConfirmFrame = -1;
        private Vector2Int _heldDirection;
        private float _nextMoveTime;
        private bool _waitForStickRelease;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize() => EnsureInstance();

        private static GamepadUiNavigator EnsureInstance()
        {
            if (_instance != null) return _instance;
            var root = new GameObject("Gamepad UI Navigation");
            return root.AddComponent<GamepadUiNavigator>();
        }

        // 小游戏由运行时创建，显式登记避免每帧搜索全场景。
        public static void RegisterValdi(ValdiGame game)
        {
            if (!Application.isPlaying || game == null) return;
            var navigator = EnsureInstance();
            if (!navigator._valdi.Contains(game)) navigator._valdi.Add(game);
        }

        public static void UnregisterValdi(ValdiGame game)
        {
            if (_instance != null) _instance._valdi.Remove(game);
        }

        private void Awake()
        {
            if (!Application.isPlaying) return;
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += SceneLoaded;
            SceneManager.sceneUnloaded += SceneUnloaded;
            RefreshSceneBindings();
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode) => RefreshSceneBindings();
        private void SceneUnloaded(Scene scene) => RefreshSceneBindings();

        private void RefreshSceneBindings()
        {
            ClearOwnedFocus();
            _saveMenus = FindObjectsOfType<SaveMenuController>(true);
            _pauseMenus = FindObjectsOfType<PauseMenuController>(true);
            _passwords = FindObjectsOfType<PasswordPanel>(true);
            _endings = FindObjectsOfType<EndingView>(true);
            _credits = FindObjectsOfType<CreditsPanel>(true);
            _valdi.Clear();
            _valdi.AddRange(FindObjectsOfType<ValdiGame>(true));
            _scope = default;
            _scopeStamp = 0;
            _eventSystem = EventSystem.current;
            foreach (var button in FindObjectsOfType<Button>(true)) AttachPointerFeedback(button);
        }

        private void Update()
        {
            _eventSystem = EventSystem.current;
            if (_eventSystem == null || !_eventSystem.isActiveAndEnabled) return;
            // Submit 只走本桥；StandaloneInputModule 继续处理鼠标和触屏。
            _eventSystem.sendNavigationEvents = false;
            if (!Application.isFocused) { ClearOwnedFocus(); return; }

            Scope next = ResolveScope();
            _controls.Clear();
            if (next.Root != null && next.Password == null)
                next.Root.GetComponentsInChildren(false, _controls);
            int stamp = GetScopeStamp(next);
            bool changed = next.Root != _scope.Root || next.Version != _scope.Version || stamp != _scopeStamp;
            if (changed)
            {
                ClearOwnedFocus();
                _scope = next;
                _scopeStamp = stamp;
                _focusedDigit = 0;
                _heldDirection = Vector2Int.zero;
                _waitForStickRelease = GamepadInput.Navigation.sqrMagnitude > .25f;
                _suppressConfirmFrame = Time.frameCount;
                foreach (var control in _controls) if (control is Button button) AttachPointerFeedback(button);
            }
            else _scope = next;

            if (_scope.Root == null || !GamepadInput.Available || !GamepadInput.UsingGamepad)
            {
                ClearOwnedFocus();
                _heldDirection = Vector2Int.zero;
                return;
            }

            bool focusedNow = EnsureFocus();
            if (focusedNow) _suppressConfirmFrame = Time.frameCount;

            // 暂停控制器执行顺序更早，已经处理的 B/Start 不会在这里再退一层。
            if (GamepadInput.CancelDown && GamepadInput.ConsumeCancel())
            {
                HandleBack();
                return;
            }

            if (GamepadInput.ConfirmDown)
            {
                ConfirmCurrent();
                return;
            }

            Vector2Int direction = ReadNavigationPulse(GamepadInput.Navigation);
            if (direction == Vector2Int.zero) return;
            if (_scope.Password != null) NavigatePassword(direction);
            else NavigateControls(direction);
        }

        private static void AttachPointerFeedback(Button button)
        {
            if (button != null && button.GetComponent<UiPointerFeedback>() == null)
                button.gameObject.AddComponent<UiPointerFeedback>();
        }

        private void ConfirmCurrent()
        {
            if (!GamepadInput.ConsumeConfirm()) return;
            // 第一次 A 只建立焦点；新显示的确认框必须重新按一次才提交。
            if (Time.frameCount <= _suppressConfirmFrame) return;
            if (_scope.Password != null)
            {
                if (Time.frameCount > _scope.Password.OpenedFrame) _scope.Password.ConfirmFromButton();
            }
            else if (_ownedSelection != null && IsUsable(_ownedSelection.GetComponent<Selectable>(), _scope.Root))
                ExecuteEvents.Execute(_ownedSelection, new BaseEventData(_eventSystem), ExecuteEvents.submitHandler);
        }

        private Scope ResolveScope()
        {
            for (int i = _valdi.Count - 1; i >= 0; i--)
            {
                var game = _valdi[i];
                if (game == null) { _valdi.RemoveAt(i); continue; }
                if (game.isActiveAndEnabled && game.WantsGamepadNavigation && IsVisible(game.NavigationRoot))
                    return new Scope { Root = game.NavigationRoot, Valdi = game };
            }
            if (_endings != null)
                foreach (var ending in _endings)
                    if (ending != null && IsVisible(ending.NavigationRoot))
                        return new Scope { Root = ending.NavigationRoot, Ending = ending, Version = ending.NavigationVersion };
            if (_passwords != null)
                foreach (var password in _passwords)
                    if (password != null && password.isActiveAndEnabled && IsVisible(password.NavigationRoot))
                        return new Scope { Root = password.NavigationRoot, Password = password, Version = password.OpenedFrame };
            if (_saveMenus != null)
                foreach (var save in _saveMenus)
                    if (save != null && !save.IsTitle && IsVisible(save.NavigationRoot))
                        return new Scope { Root = save.NavigationRoot, Save = save };
            if (_pauseMenus != null)
                foreach (var pause in _pauseMenus)
                    if (pause != null && pause.isActiveAndEnabled && pause.IsOpen && IsVisible(pause.NavigationRoot))
                        return new Scope { Root = pause.NavigationRoot };
            if (_credits != null)
                foreach (var credits in _credits)
                    if (credits != null && credits.isActiveAndEnabled && credits.IsOpen && IsVisible(credits.NavigationRoot))
                        return new Scope { Root = credits.NavigationRoot, Credits = credits };
            if (_saveMenus != null)
                foreach (var save in _saveMenus)
                    if (save != null && save.IsTitle && IsVisible(save.NavigationRoot))
                        return new Scope { Root = save.NavigationRoot, Save = save };
            return default;
        }

        private static bool IsVisible(GameObject root)
        {
            if (root == null || !root.activeInHierarchy) return false;
            var canvas = root.GetComponentInParent<Canvas>();
            return canvas == null || canvas.isActiveAndEnabled;
        }

        private static bool IsUsable(Selectable target, GameObject scope)
        {
            return target != null && scope != null && target.IsActive() && target.IsInteractable() &&
                target.transform.IsChildOf(scope.transform) && IsVisible(target.gameObject);
        }

        private int GetScopeStamp(Scope scope)
        {
            unchecked
            {
                int stamp = scope.Root != null ? scope.Root.GetInstanceID() : 0;
                if (scope.Password != null) return stamp;
                // 控件会在小游戏/结局菜单内切换，复用小列表检测变化，不依赖 Auto 导航。
                foreach (var control in _controls)
                    if (IsUsable(control, scope.Root)) stamp = stamp * 31 + control.GetInstanceID();
                return stamp;
            }
        }

        private bool EnsureFocus()
        {
            if (_scope.Password != null)
            {
                var slot = _scope.Password.GetSlot(_focusedDigit);
                if (slot == null || !slot.isActiveAndEnabled) return false;
                if (_ownedSelection == slot.gameObject && _eventSystem.currentSelectedGameObject == slot.gameObject) return false;
                FocusDigit();
                return true;
            }
            if (_scope.Ending != null && _scope.Ending.NavigationLocked) return false;
            var selected = _eventSystem.currentSelectedGameObject != null ?
                _eventSystem.currentSelectedGameObject.GetComponent<Selectable>() : null;
            if (IsUsable(selected, _scope.Root) && _ownedSelection == selected.gameObject)
            {
                return false;
            }
            Selectable preferred = _scope.Ending != null ? _scope.Ending.PreferredNavigationTarget :
                _scope.Save != null ? _scope.Save.PreferredNavigationTarget : null;
            if (!IsUsable(preferred, _scope.Root)) preferred = FindFirstControl();
            if (preferred == null) return false;
            SetSelection(preferred);
            return true;
        }

        private Selectable FindFirstControl()
        {
            Selectable best = null;
            Vector2 bestPosition = default;
            foreach (var control in _controls)
            {
                if (!IsUsable(control, _scope.Root)) continue;
                Vector2 position = Centre(control);
                if (best == null || position.y > bestPosition.y + 1f ||
                    (Mathf.Abs(position.y - bestPosition.y) <= 1f && position.x < bestPosition.x))
                { best = control; bestPosition = position; }
            }
            return best;
        }

        private void SetSelection(Selectable control)
        {
            if (!IsUsable(control, _scope.Root)) return;
            _ownedSelection = control.gameObject;
            _eventSystem.SetSelectedGameObject(_ownedSelection);
        }

        private static Vector2 Centre(Selectable control)
        {
            var rect = control.transform as RectTransform;
            return rect != null ? (Vector2)rect.TransformPoint(rect.rect.center) : (Vector2)control.transform.position;
        }

        private void NavigateControls(Vector2Int direction)
        {
            if (_ownedSelection == null) return;
            var current = _ownedSelection.GetComponent<Selectable>();
            if (!IsUsable(current, _scope.Root)) return;
            var slider = current as Slider;
            if (slider != null && direction.x != 0)
            {
                float step = slider.wholeNumbers ? 1f : (slider.maxValue - slider.minValue) * .05f;
                bool reversed = slider.direction == Slider.Direction.RightToLeft;
                slider.value += step * direction.x * (reversed ? -1f : 1f);
                return;
            }
            Vector2 origin = Centre(current);
            Selectable next = null;
            float bestScore = float.NegativeInfinity;
            foreach (var candidate in _controls)
            {
                if (candidate == current || !IsUsable(candidate, _scope.Root)) continue;
                Vector2 offset = Centre(candidate) - origin;
                float along = Vector2.Dot(direction, offset);
                if (along <= .01f) continue;
                float score = along / Mathf.Max(.01f, offset.sqrMagnitude);
                if (score > bestScore) { bestScore = score; next = candidate; }
            }
            if (next != null) SetSelection(next);
        }

        private Vector2Int ReadNavigationPulse(Vector2 navigation)
        {
            Vector2Int direction = Vector2Int.zero;
            if (navigation.sqrMagnitude >= .25f)
                direction = Mathf.Abs(navigation.x) > Mathf.Abs(navigation.y) ?
                    new Vector2Int(navigation.x > 0f ? 1 : -1, 0) : new Vector2Int(0, navigation.y > 0f ? 1 : -1);
            if (_waitForStickRelease)
            {
                if (direction == Vector2Int.zero) _waitForStickRelease = false;
                return Vector2Int.zero;
            }
            if (direction == Vector2Int.zero) { _heldDirection = direction; return direction; }
            if (direction != _heldDirection)
            {
                _heldDirection = direction;
                _nextMoveTime = Time.unscaledTime + .4f;
                return direction;
            }
            if (Time.unscaledTime < _nextMoveTime) return Vector2Int.zero;
            _nextMoveTime = Time.unscaledTime + .12f;
            return direction;
        }

        private void NavigatePassword(Vector2Int direction)
        {
            if (_scope.Password == null || !_scope.Password.IsOpen) return;
            if (direction.x != 0 && _scope.Password.SlotCount > 0)
            {
                _focusedDigit = (_focusedDigit + direction.x + _scope.Password.SlotCount) % _scope.Password.SlotCount;
                FocusDigit();
            }
            else if (direction.y != 0) _scope.Password.StepDigit(_focusedDigit, direction.y);
        }

        private void FocusDigit()
        {
            if (_scope.Password == null) return;
            for (int i = 0; i < _scope.Password.SlotCount; i++)
            {
                var slot = _scope.Password.GetSlot(i);
                if (slot != null) slot.SetGamepadFocused(i == _focusedDigit);
            }
            var focused = _scope.Password.GetSlot(_focusedDigit);
            _ownedSelection = focused != null ? focused.gameObject : null;
            _eventSystem.SetSelectedGameObject(_ownedSelection);
        }

        private void HandleBack()
        {
            if (_scope.Valdi != null) _scope.Valdi.HandleGamepadBack();
            else if (_scope.Ending != null) _scope.Ending.HandleGamepadBack();
            else if (_scope.Password != null) _scope.Password.Close();
            else if (_scope.Save != null) _scope.Save.HandleBack();
            else if (_scope.Credits != null) _scope.Credits.Close();
        }

        private void ClearOwnedFocus()
        {
            if (_scope.Password != null)
                for (int i = 0; i < _scope.Password.SlotCount; i++)
                    if (_scope.Password.GetSlot(i) != null) _scope.Password.GetSlot(i).SetGamepadFocused(false);
            if (_eventSystem != null && _ownedSelection != null && _eventSystem.currentSelectedGameObject == _ownedSelection)
                _eventSystem.SetSelectedGameObject(null);
            _ownedSelection = null;
        }

        private void OnDisable() => ClearOwnedFocus();
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneUnloaded -= SceneUnloaded;
            if (_instance == this) _instance = null;
        }
    }
}
