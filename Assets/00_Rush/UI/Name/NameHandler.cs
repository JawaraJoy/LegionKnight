using UnityEngine;
using UnityEngine.Events;

namespace LegionKnight
{
    public partial class NameHandler : MonoBehaviour
    {
        [SerializeField] private UnityEvent<string> m_OnNameChanged = new();
        [SerializeField] private UnityEvent<string> m_OnNameFailToChanged = new();

        public async void ChangeName(string newName)
        {
            try
            {
                await Player.Instance.RenamePlayerAsync(newName);
                OnNameChangedInvoke(Player.Instance.PlayerName);
            }
            catch (Rush.PlayerNameTakenException) { OnNameFailedInvoke("This name is already taken. Try another name."); }
            catch (System.ArgumentException) { OnNameFailedInvoke("Please choose another name."); }
            catch (System.Exception) { OnNameFailedInvoke("Couldn’t check this name. Please try again."); }
        }

        private void OnNameChangedInvoke(string name) => m_OnNameChanged?.Invoke(name);
        private void OnNameFailedInvoke(string message) => m_OnNameFailToChanged?.Invoke(message);
    }
}
