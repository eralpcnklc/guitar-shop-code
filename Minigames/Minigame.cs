using System;
using UnityEngine;


namespace GuitarShop.Minigames
{
    /// <summary>
    /// Tum mini oyunlarin taban sinifi.Sadece oynayan oyuncunun bilgisayarinda calisir.Bitince finished ile haber verir
    /// </summary>
    public abstract class Minigame : MonoBehaviour
    {
        public event Action<bool> Finished;

        public abstract void Begin(GameObject model);
        public abstract void Stop();

        protected void Finish(bool success)
        {
            Stop();
            Finished?.Invoke(success);
        }

    }
}
