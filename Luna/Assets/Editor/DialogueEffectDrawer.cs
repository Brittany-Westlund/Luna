#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(LevelDialogueManager.DialogueEffect))]
public class DialogueEffectDrawer : PropertyDrawer
{
    private static readonly HashSet<string> expandedMovement = new HashSet<string>();

    private class Row
    {
        public SerializedProperty property;
        public string label;
        public int indent;
        public bool movementFoldout;
    }

    private static float Line => EditorGUIUtility.singleLineHeight;
    private static float Space => EditorGUIUtility.standardVerticalSpacing;

    private string MovementKey(SerializedProperty property)
    {
        var target = property.serializedObject.targetObject;
        return (target != null ? target.GetInstanceID().ToString() : "0") + ":" + property.propertyPath;
    }

    private void Add(List<Row> rows, SerializedProperty parent, string name,
        string label = null, int indent = 0)
    {
        SerializedProperty child = parent.FindPropertyRelative(name);
        if (child != null)
            rows.Add(new Row { property = child, label = label, indent = indent });
    }

    private bool IsTrue(SerializedProperty parent, string name)
    {
        var child = parent.FindPropertyRelative(name);
        return child != null && (child.boolValue || child.hasMultipleDifferentValues);
    }

    private List<Row> BuildRows(SerializedProperty parent)
    {
        var rows = new List<Row>();
        Add(rows, parent, "timing");
        Add(rows, parent, "actionType");
        Add(rows, parent, "allowRepeatTrigger");
        Add(rows, parent, "delay", "Delay (Seconds)");

        var action = (LevelDialogueManager.EffectActionType)
            parent.FindPropertyRelative("actionType").intValue;

        switch (action)
        {
            case LevelDialogueManager.EffectActionType.SetGameObjectActiveTrue:
            case LevelDialogueManager.EffectActionType.SetGameObjectActiveFalse:
                Add(rows, parent, "targetObject", "Target GameObject");
                Add(rows, parent, "toggleFadeDuration", "Fade Duration");
                break;

            case LevelDialogueManager.EffectActionType.SetSpriteRendererEnabledTrue:
            case LevelDialogueManager.EffectActionType.SetSpriteRendererEnabledFalse:
                Add(rows, parent, "targetSpriteRenderer");
                Add(rows, parent, "toggleFadeDuration", "Fade Duration");
                break;

            case LevelDialogueManager.EffectActionType.SetComponentEnabledTrue:
            case LevelDialogueManager.EffectActionType.SetComponentEnabledFalse:
                Add(rows, parent, "targetComponent");
                var component = parent.FindPropertyRelative("targetComponent");
                if (component.objectReferenceValue is SpriteRenderer ||
                    component.hasMultipleDifferentValues)
                    Add(rows, parent, "toggleFadeDuration", "Fade Duration");
                break;

            case LevelDialogueManager.EffectActionType.SetCanvasGroupAlpha:
            case LevelDialogueManager.EffectActionType.FadeCanvasGroupAlpha:
            case LevelDialogueManager.EffectActionType.SetCanvasGroupInteractable:
            case LevelDialogueManager.EffectActionType.SetCanvasGroupBlocksRaycasts:
                Add(rows, parent, "targetCanvasGroup");
                // Preserve the existing GameObject fallback for resolving a CanvasGroup.
                Add(rows, parent, "targetObject", "Fallback GameObject");
                if (action == LevelDialogueManager.EffectActionType.SetCanvasGroupAlpha ||
                    action == LevelDialogueManager.EffectActionType.FadeCanvasGroupAlpha)
                    Add(rows, parent, "targetAlpha");
                if (action == LevelDialogueManager.EffectActionType.FadeCanvasGroupAlpha)
                    Add(rows, parent, "fadeDuration", "Fade Duration");
                if (action == LevelDialogueManager.EffectActionType.SetCanvasGroupInteractable)
                    Add(rows, parent, "canvasGroupInteractable", "Interactable");
                if (action == LevelDialogueManager.EffectActionType.SetCanvasGroupBlocksRaycasts)
                    Add(rows, parent, "canvasGroupBlocksRaycasts", "Blocks Raycasts");
                break;

            case LevelDialogueManager.EffectActionType.MoveGameObjectByX:
                Add(rows, parent, "targetObject", "Target GameObject");
                Add(rows, parent, "xDistance", "X Distance");
                Add(rows, parent, "movementSpeed");
                Add(rows, parent, "deactivateOnArrival");
                rows.Add(new Row { label = "Advanced Movement Settings", movementFoldout = true });

                if (expandedMovement.Contains(MovementKey(parent)))
                {
                    Add(rows, parent, "movementEaseDuration", null, 1);
                    Add(rows, parent, "spriteFlipMode", null, 1);
                    Add(rows, parent, "defaultFacingDirection", null, 1);
                    Add(rows, parent, "includeInactiveSprites", null, 1);
                    Add(rows, parent, "targetSpriteRenderer", "Fallback Sprite Renderer", 1);
                    Add(rows, parent, "walkingSpriteRenderer", null, 1);
                    Add(rows, parent, "switchSpriteWhileMoving", null, 1);
                    if (IsTrue(parent, "switchSpriteWhileMoving"))
                    {
                        Add(rows, parent, "walkingSprite", null, 2);
                        Add(rows, parent, "restoreOriginalSpriteOnArrival", "Restore Original Sprite", 2);
                    }
                    Add(rows, parent, "arrivalSprite", null, 1);
                    Add(rows, parent, "enableWalkingBob", null, 1);
                    if (IsTrue(parent, "enableWalkingBob"))
                    {
                        Add(rows, parent, "walkingBobTarget", null, 2);
                        Add(rows, parent, "bobHeight", null, 2);
                        Add(rows, parent, "stepsPerSecond", null, 2);
                    }
                    Add(rows, parent, "walkingAnimator", null, 1);
                    var animator = parent.FindPropertyRelative("walkingAnimator");
                    if (animator.objectReferenceValue != null || animator.hasMultipleDifferentValues)
                        Add(rows, parent, "walkingBoolParameter", null, 2);
                }
                break;
        }

        Add(rows, parent, "useCustomInteractionFeedback", "Custom Interaction Feedback");
        if (IsTrue(parent, "useCustomInteractionFeedback"))
            Add(rows, parent, "customInteractionFeedbackTarget", "Feedback Target", 1);

        Add(rows, parent, "playSFX", "Play SFX");
        if (IsTrue(parent, "playSFX"))
        {
            Add(rows, parent, "sfxClip", "SFX Clip", 1);
            Add(rows, parent, "sfxVolume", "Volume", 1);
            Add(rows, parent, "spatializeSFX", "Spatialize SFX", 1);
        }

        return rows;
    }

    private GUIContent RowLabel(Row row)
    {
        return new GUIContent(row.label ?? row.property.displayName, row.property.tooltip);
    }

    private float RowHeight(Row row)
    {
        return row.movementFoldout ? Line : EditorGUI.GetPropertyHeight(row.property, RowLabel(row), true);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float height = Line;
        if (property.isExpanded)
            foreach (Row row in BuildRows(property))
                height += Space + RowHeight(row);
        return height;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        int originalIndent = EditorGUI.indentLevel;
        try
        {
            bool wasExpanded = property.isExpanded;
            var action = property.FindPropertyRelative("actionType");
            string actionName = action.hasMultipleDifferentValues ? "Mixed Actions" :
                action.enumDisplayNames[action.enumValueIndex];
            var header = new GUIContent(label.text + " — " + actionName, label.tooltip);
            Rect line = new Rect(position.x, position.y, position.width, Line);
            property.isExpanded = EditorGUI.Foldout(line, property.isExpanded, header, true);
            if (!property.isExpanded || !wasExpanded)
                return;

            // Build once so edits that change the rows are reflected on the next repaint.
            List<Row> rows = BuildRows(property);
            float y = position.y + Line + Space;
            foreach (Row row in rows)
            {
                EditorGUI.indentLevel = originalIndent + 1 + row.indent;
                float height = RowHeight(row);
                Rect rect = new Rect(position.x, y, position.width, height);

                if (row.movementFoldout)
                {
                    string key = MovementKey(property);
                    bool expanded = EditorGUI.Foldout(rect, expandedMovement.Contains(key), row.label, true);
                    if (expanded) expandedMovement.Add(key);
                    else expandedMovement.Remove(key);
                }
                else
                {
                    EditorGUI.PropertyField(rect, row.property, RowLabel(row), true);
                }
                y += height + Space;
            }
        }
        finally
        {
            EditorGUI.indentLevel = originalIndent;
            EditorGUI.EndProperty();
        }
    }
}
#endif
