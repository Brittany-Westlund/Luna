using UnityEngine;

public class StateTrigger : MonoBehaviour
{
    [System.Serializable]
    public class TargetEntry
    {
        public GameObject targetObject;
        public Component targetComponent;
        public bool setActive = true;
    }

    [Header("Watch")]
    public GameObject sourceObject;
    public Component sourceComponent;

    [Header("Trigger")]
    public bool triggerWhenActive = true;
    public bool triggerOnStart = false;

    [Header("Single Target (Optional)")]
    public GameObject targetObject;
    public Component targetComponent;

    [Header("Multiple Targets (Shared State)")]
    public GameObject[] targetObjects;
    public Component[] targetComponents;
    public bool setTargetActive = true;

    [Header("Individual Target States")]
    public TargetEntry[] targets;

    private bool lastState;

    private void OnEnable()
    {
        lastState = GetSourceState();

        if (triggerOnStart && lastState == triggerWhenActive)
            ApplyTargetState();
    }

    private void Update()
    {
        bool currentState = GetSourceState();

        if (currentState == lastState)
            return;

        lastState = currentState;

        if (currentState == triggerWhenActive)
            ApplyTargetState();
    }

    private bool GetSourceState()
    {
        if (sourceComponent != null)
        {
            if (!sourceComponent.gameObject.activeInHierarchy)
                return false;

            if (sourceComponent is Behaviour behaviour)
                return behaviour.enabled;

            if (sourceComponent is Renderer renderer)
                return renderer.enabled;

            if (sourceComponent is Collider2D collider2D)
                return collider2D.enabled;

            if (sourceComponent is Collider collider)
                return collider.enabled;

            return false;
        }

        return sourceObject != null &&
               sourceObject.activeInHierarchy;
    }

    private void ApplyTargetState()
    {
        if (targetComponent != null)
            SetComponentState(targetComponent, setTargetActive);
        else if (targetObject != null)
            targetObject.SetActive(setTargetActive);

        if (targetObjects != null)
        {
            foreach (GameObject obj in targetObjects)
            {
                if (obj != null)
                    obj.SetActive(setTargetActive);
            }
        }

        if (targetComponents != null)
        {
            foreach (Component component in targetComponents)
            {
                if (component != null)
                    SetComponentState(component, setTargetActive);
            }
        }

        if (targets != null)
        {
            foreach (TargetEntry target in targets)
            {
                if (target == null)
                    continue;

                if (target.targetComponent != null)
                    SetComponentState(
                        target.targetComponent,
                        target.setActive
                    );
                else if (target.targetObject != null)
                    target.targetObject.SetActive(target.setActive);
            }
        }
    }

    private void SetComponentState(Component component, bool state)
    {
        if (component is Behaviour behaviour)
            behaviour.enabled = state;

        else if (component is Renderer renderer)
            renderer.enabled = state;

        else if (component is Collider2D collider2D)
            collider2D.enabled = state;

        else if (component is Collider collider)
            collider.enabled = state;
    }
}