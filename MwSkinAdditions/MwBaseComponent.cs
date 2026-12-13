using UnityEngine;

namespace MwSkinAdditions {
    public abstract class MwBaseComponent : MonoBehaviour {
        public enum DeletionContext {
            BeforeSkinChanged = 0,
            AfterSkinChanged = 1,
        }

        public bool beingDeleted { get; private set; }

        public virtual DeletionContext deletionContext => DeletionContext.AfterSkinChanged;

        public virtual void OnSwapWith<T>(T oldComponent) where T : MwBaseComponent { }

        public abstract void Init(EventSub eventSub);

        public virtual void MarkForDeletion() {
            beingDeleted = true;
            Destroy(this);
        }
    }
}
