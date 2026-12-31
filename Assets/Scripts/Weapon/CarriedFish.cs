using Fishwing.Combat;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 마을과 전투를 오가는 동안 물고기를 맡아 두는 곳. 든 물고기 한 마리와 쟁여둔 물고기 한 마리, 각각의 남은 내구도를 기억한다.
    /// - 맡기는 곳: 씬을 바꾸기 직전의 FishingCatch.CarryAcross. 돌려받는 곳: 새 씬의 FishingCatch.Start(TakeCarried).
    /// - 비우는 곳: 새 게임을 시작하는 NewRun. 죽으면 물고기도 잃는다.
    /// 종류만 적어 두지 않고 오브젝트째 옮기는(DontDestroyOnLoad) 이유: 다음 씬에서 프리팹을 찾아 다시 만들지 않아도 되고, 새 물고기가 생겨도 고칠 것이 없다.
    /// </summary>
    public static class CarriedFish
    {
        /// <summary>맡아 둔 물고기 한 마리. fish와 body는 같은 물고기를 가리킨다</summary>
        private struct Entry
        {
            public IFishable Fish; // 무기로서의 물고기
            public Component Body; // 그 컴포넌트. 비어 있으면 맡은 것이 없다
            public float Durability; // 맡길 때 남아 있던 내구도
        }

        private static Entry held; // 손에 들고 있던 물고기
        private static Entry stored; // 쟁여둔 물고기

        #region Forget / Clear - 비우기
        /// <summary>
        /// 플레이를 시작할 때 지난 플레이의 값을 잊는다. Unity가 첫 씬을 읽기 전에 호출한다.
        /// 오브젝트를 없애지 않는 이유: 에디터에서 플레이를 멈추면 물고기는 이미 사라졌고 static 값만 남아 있다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => held = stored = default;

        /// <summary>
        /// 맡아 둔 물고기를 없앤다. NewRun.Clear가 호출한다.
        /// 이유: DontDestroyOnLoad로 옮긴 오브젝트는 씬이 바뀌어도 남아서, 직접 없애지 않으면 새 게임까지 따라온다.
        /// </summary>
        public static void Clear()
        {
            if (held.Body != null) Object.Destroy(held.Body.gameObject);
            if (stored.Body != null) Object.Destroy(stored.Body.gameObject);
            Forget();
        }
        #endregion

        #region Put - 맡기기
        /// <summary>들고 있던 물고기를 맡긴다. FishingCatch.CarryAcross가 호출한다</summary>
        public static void PutHeld(IFishable fish, Component body, float durability) => held = Pack(fish, body, durability);

        /// <summary>쟁여둔 물고기를 맡긴다. FishingCatch.CarryAcross가 호출한다</summary>
        public static void PutStored(IFishable fish, Component body, float durability) => stored = Pack(fish, body, durability);

        /// <summary>
        /// 물고기를 끄고 찌에서 떼어 씬이 바뀌어도 남게 한다. 위의 두 함수가 호출한다.
        /// 먼저 떼는 이유: DontDestroyOnLoad는 부모가 없는 오브젝트에만 듣는다. 찌에 붙은 채로는 찌와 함께 사라진다.
        /// </summary>
        private static Entry Pack(IFishable fish, Component body, float durability)
        {
            body.gameObject.SetActive(false); // 씬이 바뀌는 사이에 공중에 떠 보이지 않게
            body.transform.SetParent(null);
            Object.DontDestroyOnLoad(body.gameObject);
            return new Entry { Fish = fish, Body = body, Durability = durability };
        }
        #endregion

        #region Take - 돌려받기
        /// <summary>맡긴 든 물고기를 돌려받는다. 없으면 false. FishingCatch.TakeCarried가 호출한다</summary>
        public static bool TakeHeld(out IFishable fish, out Component body, out float durability) => Take(ref held, out fish, out body, out durability);

        /// <summary>맡긴 쟁여둔 물고기를 돌려받는다. 없으면 false. FishingCatch.TakeCarried가 호출한다</summary>
        public static bool TakeStored(out IFishable fish, out Component body, out float durability) => Take(ref stored, out fish, out body, out durability);

        /// <summary>
        /// 칸 하나를 꺼내고 비운다. 위의 두 함수가 호출한다. 꺼낸 물고기를 새 찌에 붙이면 새 씬의 오브젝트가 되어, 다음부터는 전처럼 씬과 함께 사라진다.
        /// ref로 받는 이유: struct는 그냥 넘기면 복사본이라, 비워도 원래 칸이 그대로 남는다.
        /// </summary>
        private static bool Take(ref Entry entry, out IFishable fish, out Component body, out float durability)
        {
            bool found = entry.Body != null; // 맡은 물고기가 있는지
            fish = found ? entry.Fish : null;
            body = found ? entry.Body : null;
            durability = entry.Durability;
            entry = default;
            return found;
        }
        #endregion
    }
}
