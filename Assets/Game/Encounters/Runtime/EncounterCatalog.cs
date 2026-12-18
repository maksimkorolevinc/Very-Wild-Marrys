using System;
using System.Collections.Generic;
using UnityEngine;

namespace Encounters
{
    /// <summary>
    /// Каталог EncounterDefinition, доступных текущей игровой сессии.
    ///
    /// ВАЖНО ДЛЯ UNITY:
    /// ScriptableObject лежит в файле EncounterCatalog.cs с тем же именем класса.
    /// Unity связывает serialized asset с MonoScript именно через этот файл.
    /// Раньше EncounterCatalog жил вторым ScriptableObject в EncounterDefinition.cs,
    /// из-за чего сгенерированный .asset мог получить m_Script = 0.
    /// </summary>
    [CreateAssetMenu(
        fileName = "EncounterCatalog",
        menuName = "Very Wild Marry's/Encounters/Encounter Catalog")]
    public sealed class EncounterCatalog : ScriptableObject
    {
        [SerializeField] private EncounterDefinition[] encounters =
            Array.Empty<EncounterDefinition>();

        public IReadOnlyList<EncounterDefinition> Encounters => encounters;

#if UNITY_EDITOR
        public void EditorConfigure(EncounterDefinition[] configuredEncounters)
        {
            encounters = configuredEncounters ?? Array.Empty<EncounterDefinition>();
        }
#endif
    }
}
