using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace ModSource
{
    internal static class Il2CppUi
    {
        public static RectTransform Rect(this Component component)
        {
            return component == null ? null : component.transform.TryCast<RectTransform>();
        }

        public static RectTransform Rect(this GameObject gameObject)
        {
            return gameObject == null ? null : gameObject.transform.TryCast<RectTransform>();
        }

        public static Il2CppStructArray<Vector3> WorldCorners(RectTransform rect)
        {
            var corners = new Il2CppStructArray<Vector3>(4);
            rect.GetWorldCorners(corners);
            return corners;
        }

        public static GameObject NewUiObject(string name)
        {
            return new GameObject(name, new Il2CppReferenceArray<Il2CppSystem.Type>(new[] { Il2CppType.Of<RectTransform>() }));
        }

        public static T Ensure<T>(GameObject target) where T : Component
        {
            var existing = target.GetComponent<T>();
            return existing != null ? existing : target.AddComponent<T>();
        }

        public static string Path(Transform transform)
        {
            var parts = new List<string>();
            for (var t = transform; t != null; t = t.parent)
            {
                parts.Add(t.name);
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name == name)
                {
                    return child;
                }

                var nested = FindDeep(child, name);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
