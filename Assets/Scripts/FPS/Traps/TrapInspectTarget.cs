using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Znacznik dokładnego hitboxa inspekcji umieszczany wyłącznie na fizycznym modelu pułapki
    /// (np. na płycie ściennej pułapki prądowej lub desce pułapki podłogowej),
    /// dzięki czemu patrzenie w pustą strefę rażenia nie otwiera panelu statystyk.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrapInspectTarget : MonoBehaviour
    {
        public IInspectableTrap GetTrap()
        {
            return GetComponentInParent<IInspectableTrap>();
        }
    }
}
