using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fallaball.Game
{
    /// <summary>Minimal component pool. Pre-warm it, then Get/Release never allocate or Instantiate during a run.</summary>
    public sealed class ObjectPool<T> where T : Component
    {
        private readonly Stack<T> _free = new Stack<T>();
        private readonly Func<T> _create;
        private readonly Transform _holder;
        public int CountCreated { get; private set; }
        public int CountInUse => CountCreated - _free.Count;

        public ObjectPool(Func<T> create, Transform holder, int prewarm = 0)
        {
            _create = create; _holder = holder;
            for (int i = 0; i < prewarm; i++) Release(Make());
        }

        private T Make() { CountCreated++; var t = _create(); t.transform.SetParent(_holder, false); return t; }

        public T Get()
        {
            T t = _free.Count > 0 ? _free.Pop() : Make();
            t.gameObject.SetActive(true);
            return t;
        }

        public void Release(T t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            t.transform.SetParent(_holder, false);
            _free.Push(t);
        }
    }
}
