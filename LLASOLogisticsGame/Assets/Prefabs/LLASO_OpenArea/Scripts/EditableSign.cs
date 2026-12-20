using TMPro;
using UnityEngine;

namespace LLASO.OpenArea
{
    // Sign with editable text. Change "Text" in the Inspector; every face (front, and back on hanging signs) updates.
    [ExecuteAlways]
    public class EditableSign : MonoBehaviour
    {
        [TextArea(1, 3)] public string text = "SIGN";
        public Color textColor = Color.white;
        [Tooltip("Text faces. Filled by LLASO > Build Open Area Decorations.")]
        public TextMeshPro[] faces = new TextMeshPro[0];

        protected virtual string DisplayText { get { return text; } }

        protected virtual void OnEnable() { Apply(); }

#if UNITY_EDITOR
        protected virtual void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () => { if (this != null) Apply(); };
        }
#endif

        public void Apply()
        {
            if (faces == null) return;
            string s = DisplayText;
            foreach (TextMeshPro f in faces)
            {
                if (f == null) continue;
                if (f.text != s) f.text = s;
                f.color = textColor;
            }
        }
    }
}
