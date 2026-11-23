#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Rush.Tests
{
    public sealed class DirectHealPoolTests
    {
        private const BindingFlags c_PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const float c_ReturnDelay = 1f;
        private static readonly MethodInfo s_ReturningPool = typeof(DirectHeal).GetMethod("ReturningPool", c_PrivateInstance);
        private static readonly FieldInfo s_Parent = typeof(AbilityDeliver).GetField("m_DeliverTransform", c_PrivateInstance);
        private static readonly FieldInfo s_Active = typeof(DirectHeal).GetField("m_ActiveHealer", c_PrivateInstance);
        private static readonly FieldInfo s_Pool = typeof(DirectHeal).GetField("m_HealerPool", c_PrivateInstance);
        private GameObject m_OwnerObject;
        private GameObject m_HealerObject;
        private GameObject m_ParentObject;
        private DirectHeal m_Owner;
        private Healer m_Healer;
        private List<Healer> Active => (List<Healer>)s_Active.GetValue(m_Owner);
        private Queue<Healer> Pool => (Queue<Healer>)s_Pool.GetValue(m_Owner);
        private IEnumerator ReturnRoutine => (IEnumerator)s_ReturningPool.Invoke(m_Owner, new object[] { m_Healer, c_ReturnDelay });

        [SetUp]
        public void Before()
        {
            m_OwnerObject = new GameObject("DirectHeal pool owner");
            m_Owner = m_OwnerObject.AddComponent<DirectHeal>();
            m_ParentObject = new GameObject("DirectHeal pool parent");
            m_HealerObject = new GameObject("Pooled healer");
            m_Healer = m_HealerObject.AddComponent<Healer>();
            s_Parent.SetValue(m_Owner, m_ParentObject.transform);
            Active.Add(m_Healer);
        }

        [TearDown]
        public void After()
        {
            if (m_HealerObject != null) Object.DestroyImmediate(m_HealerObject);
            if (m_ParentObject != null) Object.DestroyImmediate(m_ParentObject);
            if (m_OwnerObject != null) Object.DestroyImmediate(m_OwnerObject);
        }

        [Test]
        public void DestroyedHealerDuringDelayDoesNotThrowOrEnterPool()
        {
            var routine = ReturnRoutine;
            Assert.That(routine.MoveNext(), Is.True);
            Assert.That(routine.Current, Is.TypeOf<WaitForSeconds>());
            Object.DestroyImmediate(m_HealerObject);
            Assert.DoesNotThrow(() => Assert.That(routine.MoveNext(), Is.False));
            Assert.That(Pool.Count, Is.Zero);
        }

        [Test]
        public void DestroyedOwnerDuringDelayDoesNotAccessSurvivingHealer()
        {
            var routine = ReturnRoutine;
            Assert.That(routine.MoveNext(), Is.True);
            Object.DestroyImmediate(m_OwnerObject);
            Assert.DoesNotThrow(() => Assert.That(routine.MoveNext(), Is.False));
            Assert.That(m_HealerObject.activeSelf, Is.True);
            Assert.That(m_HealerObject.transform.parent, Is.Null);
        }

        [Test]
        public void ValidDelayedReturnDisablesReparentsAndEnqueuesOnce()
        {
            var routine = ReturnRoutine;
            Assert.That(routine.MoveNext(), Is.True);
            Assert.That(routine.Current, Is.TypeOf<WaitForSeconds>());
            Assert.That(m_HealerObject.activeSelf, Is.True);
            Assert.That(Active, Does.Contain(m_Healer));
            Assert.That(Pool.Count, Is.Zero);

            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(m_HealerObject.activeSelf, Is.False);
            Assert.That(m_HealerObject.transform.parent, Is.SameAs(m_ParentObject.transform));
            Assert.That(Active.Contains(m_Healer), Is.False);
            Assert.That(Pool.Count, Is.EqualTo(1));
            Assert.That(Pool.Peek(), Is.SameAs(m_Healer));
            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(Pool.Count, Is.EqualTo(1));
        }

        [Test]
        public void DestroyedParentDuringDelayReturnsSafelyWithoutDeadTransform()
        {
            var routine = ReturnRoutine;
            Assert.That(routine.MoveNext(), Is.True);
            Object.DestroyImmediate(m_ParentObject);
            Assert.DoesNotThrow(() => Assert.That(routine.MoveNext(), Is.False));
            Assert.That(m_HealerObject.activeSelf, Is.False);
            Assert.That(m_HealerObject.transform.parent, Is.Null);
            Assert.That(Active.Contains(m_Healer), Is.False);
            Assert.That(Pool.Count, Is.EqualTo(1));
        }
    }
}
#endif
