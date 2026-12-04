using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 설정 에셋의 값을 <see cref="ConfigGroupAttribute"/> 묶음대로 접었다 펴는(▶) 모양으로 그린다.
    /// 다른 인스펙터 안에 설정 에셋을 보여 줄 때도 쓸 수 있다.
    /// 펼침 상태는 에디터를 껐다 켜도 남는다 (EditorPrefs).
    /// </summary>
    /// <example>
    /// <code>
    /// // 게임 오브젝트 인스펙터 안에 연결된 설정 에셋을 보여 주기
    /// var so = new SerializedObject(game.config);
    /// so.Update();
    /// ConfigLayout.Draw(so);
    /// so.ApplyModifiedProperties();
    /// </code>
    /// </example>
    public static class ConfigLayout
    {
        const string PrefsPrefix = "GameCore.Config.";

        /// <summary>묶음 하나. 안에 변수와 안쪽 묶음이 선언 순서대로 들어간다.</summary>
        class Group
        {
            public string Title, Path, Note;
            public readonly List<object> Items = new List<object>(); // Field 또는 Group
            public readonly Dictionary<string, Group> Children = new Dictionary<string, Group>();
        }

        class Field
        {
            public string PropertyPath;
            public bool Inline;
        }

        // 형식마다 변수 이름 → 붙은 ConfigGroup. 인스펙터는 플레이 중 매 프레임 다시 그려지므로 리플렉션 결과를 기억한다.
        static readonly Dictionary<Type, Dictionary<string, ConfigGroupAttribute>> _attributeCache =
            new Dictionary<Type, Dictionary<string, ConfigGroupAttribute>>();

        /// <summary>
        /// 설정 에셋의 모든 보이는 값을 묶음대로 그린다. 부르기 전에 <c>Update()</c>, 뒤에 <c>ApplyModifiedProperties()</c>는 부르는 쪽이 한다.
        /// </summary>
        public static void Draw(SerializedObject serializedObject)
        {
            var target = serializedObject.targetObject;
            if (target == null) return;

            var attributes = GetAttributes(target.GetType());
            var root = new Group { Path = "" };
            var current = root;

            // 저장되는 순서(부모 클래스 → 자식 클래스, 선언 순서)대로 돌며 묶음을 만든다.
            var it = serializedObject.GetIterator();
            bool enterChildren = true;
            while (it.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (it.propertyPath == "m_Script") continue;

                bool inline = false;
                if (attributes.TryGetValue(it.name, out var group))
                {
                    current = GetGroup(root, group.Path);
                    if (current.Note == null && !string.IsNullOrEmpty(group.Note)) current.Note = group.Note;
                    inline = group.Inline;
                }
                current.Items.Add(new Field { PropertyPath = it.propertyPath, Inline = inline });
            }

            // 스크립트 칸 (기본 인스펙터와 같이 맨 위, 고칠 수 없음)
            var script = serializedObject.FindProperty("m_Script");
            if (script != null)
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(script);

            string prefsKey = PrefsPrefix + target.GetType().FullName + "/";
            DrawItems(serializedObject, root, prefsKey);
        }

        static void DrawItems(SerializedObject serializedObject, Group group, string prefsKey)
        {
            foreach (var item in group.Items)
            {
                if (item is Group child)
                {
                    DrawGroup(serializedObject, child, prefsKey);
                    continue;
                }

                var field = (Field)item;
                var property = serializedObject.FindProperty(field.PropertyPath);
                if (property == null) continue;
                if (field.Inline && property.hasVisibleChildren) DrawChildren(property);
                else EditorGUILayout.PropertyField(property, true);
            }
        }

        static void DrawGroup(SerializedObject serializedObject, Group group, string prefsKey)
        {
            if (!Foldout(prefsKey + group.Path, group.Title)) return;

            EditorGUI.indentLevel++;
            if (!string.IsNullOrEmpty(group.Note)) EditorGUILayout.LabelField(group.Note, EditorStyles.wordWrappedMiniLabel);
            DrawItems(serializedObject, group, prefsKey);
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
        }

        /// <summary>"삽/파기" 같은 경로의 묶음을 찾고, 없으면 처음 나온 자리에 만든다.</summary>
        static Group GetGroup(Group root, string path)
        {
            var group = root;
            if (string.IsNullOrWhiteSpace(path)) return root;

            foreach (var raw in path.Split('/'))
            {
                string title = raw.Trim();
                if (title.Length == 0) continue;
                if (!group.Children.TryGetValue(title, out var child))
                {
                    child = new Group { Title = title, Path = group.Path.Length == 0 ? title : group.Path + "/" + title };
                    group.Children.Add(title, child);
                    group.Items.Add(child);
                }
                group = child;
            }
            return group;
        }

        /// <summary>클래스 변수의 안쪽 값들을 한 단계 접지 않고 바로 그린다.</summary>
        static void DrawChildren(SerializedProperty parent)
        {
            var it = parent.Copy();
            var end = parent.GetEndProperty();
            if (!it.NextVisible(true)) return;
            while (!SerializedProperty.EqualContents(it, end))
            {
                EditorGUILayout.PropertyField(it, true);
                if (!it.NextVisible(false)) break;
            }
        }

        static bool Foldout(string key, string title)
        {
            bool open = EditorPrefs.GetBool(key, false);
            bool next = EditorGUILayout.Foldout(open, title, true, EditorStyles.foldoutHeader);
            if (next != open) EditorPrefs.SetBool(key, next);
            return next;
        }

        /// <summary>형식과 부모 형식들의 변수에 붙은 ConfigGroup. (private 변수 포함)</summary>
        static Dictionary<string, ConfigGroupAttribute> GetAttributes(Type type)
        {
            if (_attributeCache.TryGetValue(type, out var map)) return map;

            map = new Dictionary<string, ConfigGroupAttribute>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var t = type; t != null && t != typeof(ScriptableObject); t = t.BaseType)
            {
                foreach (var field in t.GetFields(flags))
                {
                    var attribute = field.GetCustomAttribute<ConfigGroupAttribute>();
                    if (attribute != null && !map.ContainsKey(field.Name)) map.Add(field.Name, attribute);
                }
            }
            _attributeCache.Add(type, map);
            return map;
        }
    }
}
