using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Perretes.Core
{
    /// <summary>
    /// Componente rapido de 1 clic: al añadirlo desde "Add Component -> Perretes -> Auto-Configurar Perro Luchador"
    /// sobre cualquier modelo 3D en la Jerarquia, ejecuta automaticamente todo el setup de Perro Luchador
    /// (Movimiento 2.5D, IK Procedural, Combate, Perfil, Shader Cartoon y Red) y se limpia solo.
    /// </summary>
    [AddComponentMenu("Perretes/Auto-Configurar Perro Luchador (1 Clic)")]
    [DisallowMultipleComponent]
    public class DogFighterAutoSetup : MonoBehaviour
    {
#if UNITY_EDITOR
        [Tooltip("Si esta activo, se elimina este componente auxiliar tras configurar todos los scripts del perro.")]
        public bool RemoveHelperAfterSetup = true;

        private void Reset()
        {
            EditorApplication.delayCall += RunDelayedAutoSetup;
        }

        [ContextMenu("Ejecutar Auto-Setup de Perro Luchador Ahora")]
        public void RunNow()
        {
            RunDelayedAutoSetup();
        }

        private void RunDelayedAutoSetup()
        {
            if (this == null || gameObject == null) return;
            if (PrefabUtility.IsPartOfPrefabAsset(gameObject)) return;

            // Llamar por reflexion al builder de Editor para no romper compilacion de builds Standalone
            var builderType = System.Type.GetType("Perretes.EditorTools.PerretesAutoDogBuilderEditor, Assembly-CSharp-Editor");
            if (builderType != null)
            {
                var method = builderType.GetMethod("ConfigureDogFighterInstance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (method != null)
                {
                    method.Invoke(null, new object[] { gameObject, true, true });
                    EditorUtility.SetDirty(gameObject);
                    Debug.Log($"[DogFighterAutoSetup] ¡'{gameObject.name}' configurado automáticamente como Perro Luchador!");
                }
            }

            if (RemoveHelperAfterSetup && this != null)
            {
                DestroyImmediate(this);
            }
        }
#endif
    }
}
