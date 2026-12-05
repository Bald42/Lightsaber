// Источник: github.com/Tvtig/UnityLightsaber (MIT, см. Assets/GameResources/Shaders/LICENSE_UnityLightsaber_Tvtig.txt).
// Разрезание меша плоскостью, перенесено 2026-12-05 для будущего режима «резать фрукты» (docs/IDEAS.md).
// Логика не менялась: только namespace и лишний using. В игре пока не используется, под кодстайл не приводилось.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lightsaber.Game.Slicing
{
    public class Sliceable : MonoBehaviour
    {
        [SerializeField]
        private bool _isSolid = true;

        [SerializeField]
        private bool _reverseWindTriangles = false;

        [SerializeField]
        private bool _useGravity = false;

        [SerializeField]
        private bool _shareVertices = false;

        [SerializeField]
        private bool _smoothVertices = false;

        public bool IsSolid
        {
            get
            {
                return _isSolid;
            }
            set
            {
                _isSolid = value;
            }
        }

        public bool ReverseWireTriangles
        {
            get
            {
                return _reverseWindTriangles;
            }
            set
            {
                _reverseWindTriangles = value;
            }
        }

        public bool UseGravity 
        {
            get
            {
                return _useGravity;
            }
            set
            {
                _useGravity = value;
            }
        }

        public bool ShareVertices 
        {
            get
            {
                return _shareVertices;
            }
            set
            {
                _shareVertices = value;
            }
        }

        public bool SmoothVertices 
        {
            get
            {
                return _smoothVertices;
            }
            set
            {
                _smoothVertices = value;
            }
        }

    }
}
