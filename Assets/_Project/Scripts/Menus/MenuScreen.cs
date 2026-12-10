using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// One full screen of the menu system. Screens build themselves once, are pushed on and popped off
    /// by <see cref="MenuManager"/>, and tell it which control a controller should start on.
    /// </summary>
    public abstract class MenuScreen : MonoBehaviour
    {
        private bool _isBuilt;

        /// <summary>Where the controller or keyboard starts when the screen opens.</summary>
        protected Selectable First { get; set; }

        /// <summary>Esc and the controller's back button close this screen.</summary>
        public virtual bool CanGoBack => true;

        /// <summary>True when this is drawn over the 3D world with a dark backdrop.</summary>
        public virtual bool DimsWorld => true;

        public RectTransform Root { get; private set; }

        public Selectable FirstSelectable => First;

        internal void EnsureBuilt(RectTransform root)
        {
            if (_isBuilt)
            {
                return;
            }

            _isBuilt = true;
            Root = root;
            Build(root);
        }

        /// <summary>Creates the controls. Called once.</summary>
        protected abstract void Build(RectTransform root);

        /// <summary>Called every time the screen becomes the visible one: refresh what it shows.</summary>
        public virtual void OnShown()
        {
        }

        public virtual void OnHidden()
        {
        }

        /// <summary>Esc or the controller's back button.</summary>
        public virtual void OnBack()
        {
            MenuManager.Instance.Pop();
        }

        /// <summary>Called every frame while this is the top screen.</summary>
        public virtual void Tick()
        {
        }

        /// <summary>A full-screen dark layer under the window; also blocks clicks reaching the game.</summary>
        protected static Image Backdrop(RectTransform root, float alpha)
        {
            Image dim = UiKit.Box(root, "Dim", new Color(0f, 0f, 0f, alpha));
            dim.raycastTarget = true;
            UiKit.Stretch(dim.rectTransform);
            return dim;
        }
    }
}
