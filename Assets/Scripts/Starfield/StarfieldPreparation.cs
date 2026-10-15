using Perception.Ending;
using TMPro;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>只在准备期显示一句规则，不与战斗/选择菜单叠加。</summary>
    public sealed class StarfieldPreparation : MonoBehaviour
    {
        [SerializeField] private EndingBattle _battle;
        [SerializeField] private TMP_Text _label;
        private void LateUpdate(){_label.enabled=_battle.CurrentPhase==EndingBattle.Phase.Intro;}
    }
}