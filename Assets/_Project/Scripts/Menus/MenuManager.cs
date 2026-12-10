using System;
using System.Collections.Generic;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The one place that opens and closes menu screens. It keeps a stack (Back goes to the screen
    /// below), owns the canvas, looks after the cursor and makes sure a controller always has
    /// something selected. It creates itself and survives scene changes.
    /// </summary>
    public class MenuManager : MonoBehaviour
    {
        private readonly Dictionary<Type, MenuScreen> _screens = new Dictionary<Type, MenuScreen>();
        private readonly List<MenuScreen> _stack = new List<MenuScreen>();

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private LocalPlayer _player;
        private bool _lookHeld;

        public static MenuManager Instance { get; private set; }

        /// <summary>Raised when Esc (or back) is pressed and no menu screen is open.</summary>
        public static event Action EscapeWithNothingOpen;

        public bool IsOpen => _stack.Count > 0;

        public MenuScreen Top => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        public Transform CanvasTransform => _canvas.transform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            EscapeWithNothingOpen = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
            {
                return;
            }

            GameObject holder = new GameObject("Menus");
            DontDestroyOnLoad(holder);
            holder.AddComponent<MenuManager>();
        }

        private void Awake()
        {
            Instance = this;

            GameObject canvasObject = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            _scaler = canvasObject.GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.matchWidthOrHeight = 0.5f;
            ApplyScale();

            EnsureEventSystem();
            GameSettings.Changed += ApplyScale;
            LocalPlayer.Spawned += AttachPlayer;
            LocalPlayer.Despawned += DetachPlayer;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplyScale;
            LocalPlayer.Spawned -= AttachPlayer;
            LocalPlayer.Despawned -= DetachPlayer;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void ApplyScale()
        {
            float scale = Mathf.Clamp(GameSettings.UiScale, 0.6f, 1.6f);
            _scaler.referenceResolution = new Vector2(1920f, 1080f) / scale;
        }

        // The scenes have one; make sure there is always one that understands a controller and the keys.
        private void EnsureEventSystem()
        {
            if (EventSystem.current == null)
            {
                GameObject system = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(system);
            }
        }

        private void AttachPlayer(LocalPlayer player)
        {
            _player = player;
            _lookHeld = false;
            SyncCursor();
        }

        private void DetachPlayer()
        {
            _player = null;
            _lookHeld = false;
            SyncCursor();
        }

        // ---------- Screens ----------

        public T Get<T>() where T : MenuScreen
        {
            if (_screens.TryGetValue(typeof(T), out MenuScreen existing))
            {
                return (T)existing;
            }

            GameObject holder = new GameObject(typeof(T).Name, typeof(RectTransform));
            holder.transform.SetParent(_canvas.transform, false);
            RectTransform root = (RectTransform)holder.transform;
            UiKit.Stretch(root);
            T screen = holder.AddComponent<T>();
            _screens[typeof(T)] = screen;
            screen.EnsureBuilt(root);
            holder.SetActive(false);
            return screen;
        }

        /// <summary>Opens a screen on top of whatever is open.</summary>
        public T Push<T>() where T : MenuScreen
        {
            T screen = Get<T>();
            if (_stack.Contains(screen))
            {
                return screen;
            }

            if (Top != null)
            {
                Top.OnHidden();
                Top.gameObject.SetActive(false);
            }

            _stack.Add(screen);
            screen.gameObject.SetActive(true);
            screen.transform.SetAsLastSibling();
            screen.OnShown();
            Changed();
            return screen;
        }

        /// <summary>Closes everything and opens this screen alone.</summary>
        public T Show<T>() where T : MenuScreen
        {
            CloseAll();
            return Push<T>();
        }

        public void Pop()
        {
            if (_stack.Count == 0)
            {
                return;
            }

            MenuScreen top = Top;
            _stack.RemoveAt(_stack.Count - 1);
            top.OnHidden();
            top.gameObject.SetActive(false);
            if (Top != null)
            {
                Top.gameObject.SetActive(true);
                Top.OnShown();
            }

            Changed();
        }

        /// <summary>Closes one screen wherever it is in the stack.</summary>
        public void Close<T>() where T : MenuScreen
        {
            if (!_screens.TryGetValue(typeof(T), out MenuScreen screen) || !_stack.Contains(screen))
            {
                return;
            }

            if (Top == screen)
            {
                Pop();
                return;
            }

            _stack.Remove(screen);
            screen.OnHidden();
            screen.gameObject.SetActive(false);
            Changed();
        }

        public void CloseAll()
        {
            while (_stack.Count > 0)
            {
                Pop();
            }
        }

        public bool IsShown<T>() where T : MenuScreen
        {
            return _screens.TryGetValue(typeof(T), out MenuScreen screen) && _stack.Contains(screen);
        }

        // ---------- Frame ----------

        private void Update()
        {
            if (EventSystem.current == null)
            {
                EnsureEventSystem();
            }

            bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
            if (back && !KeybindRow.IsBusy)
            {
                if (Top != null)
                {
                    if (Top.CanGoBack)
                    {
                        Top.OnBack();
                    }
                }
                else
                {
                    EscapeWithNothingOpen?.Invoke();
                }
            }

            if (Top != null)
            {
                Top.Tick();
                KeepSomethingSelected();
            }

            // A cursor is needed for as long as a screen is open; the game takes it back afterwards.
            if (_player != null && (Top != null) != _lookHeld)
            {
                SyncCursor();
            }
        }

        private void KeepSomethingSelected()
        {
            EventSystem system = EventSystem.current;
            if (system == null)
            {
                return;
            }

            GameObject selected = system.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy)
            {
                return;
            }

            bool navigating = (Keyboard.current != null && (Keyboard.current.upArrowKey.wasPressedThisFrame ||
                    Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame ||
                    Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)) ||
                (Gamepad.current != null && (Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.1f ||
                    Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.5f));

            // The mouse can click away a selection; give it back as soon as a key or stick is used.
            if (navigating || selected == null && Gamepad.current != null)
            {
                SelectFirst(Top);
            }
        }

        public void SelectFirst(MenuScreen screen)
        {
            if (screen == null || EventSystem.current == null)
            {
                return;
            }

            Selectable target = screen.FirstSelectable;
            if (target == null || !target.gameObject.activeInHierarchy || !target.interactable)
            {
                target = screen.GetComponentInChildren<Selectable>(false);
            }

            EventSystem.current.SetSelectedGameObject(target != null ? target.gameObject : null);
        }

        private void Changed()
        {
            SelectFirst(Top);
            SyncCursor();
        }

        private void SyncCursor()
        {
            bool open = Top != null;
            if (_player != null && _player.Look != null)
            {
                if (open != _lookHeld)
                {
                    _lookHeld = open;
                    _player.Look.SetMenuOpen(this, open);
                }
            }
            else if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        /// <summary>The name of the scene the menus start from.</summary>
        public static bool IsGameScene(Scene scene)
        {
            return scene.name == "TestMap" || scene.name == "Sandbox";
        }
    }
}
