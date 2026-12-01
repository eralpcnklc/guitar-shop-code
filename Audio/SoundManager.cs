using System;
using System.Collections.Generic;
using UnityEngine;

namespace GuitarShop.Audio
{
public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance {get; private set;}

        [SerializeField ]private float volume = 0.5f;
        

        [Serializable]
        private struct SoundEntry
        {
            public SoundID soundID;
            public AudioClip audioClip;
        }

        [SerializeField] private List<SoundEntry> audios =new List<SoundEntry>();

        void Awake()
        {
            if(Instance != null && Instance != this)
            {
                Debug.LogError($"[{nameof(SoundManager)}] sahnede birden fazla soundmanager var");
                return;
            }
            Instance = this;
            
            
        }


        
        void OnDestroy()
        {
            if(Instance == this) Instance = null;
        }

        public void PlayAt(SoundID soundID,Vector3 soundLocation)
        {
            AudioClip audio =null;
            foreach (var aud in audios)
            {
                if (aud.soundID == soundID)
                {
                    audio = aud.audioClip; 
                    break;
                } 

            }
            if (audio == null)
            {
                Debug.LogWarning($"{soundID}Ses dosyasi bulunamadi",this);
                return;
            }
            AudioSource.PlayClipAtPoint(audio,soundLocation,volume);
            
        }
    }
}

