using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات ArmyNode: عمليات الشجرة، الحماية من الدوران، التجميع، وتكلفة الميزانية.
    /// </summary>
    public sealed class ArmyNodeTests
    {
        private static ArmyNode Node(
            string id,
            EchelonType echelon = EchelonType.Platoon,
            UnitRole role = UnitRole.Infantry,
            UnitTemplate template = null) =>
            new ArmyNode(id, id, echelon, role, Affiliation.Friendly, template);

        [Test]
        public void Constructor_RejectsEmptyId()
        {
            Assert.Throws<System.ArgumentException>(() =>
                new ArmyNode("", "x", EchelonType.Platoon, UnitRole.Infantry, Affiliation.Friendly));
        }

        [Test]
        public void AddChild_SetsParentAndChild()
        {
            var parent = Node("p", EchelonType.Company);
            var child = Node("c");

            parent.AddChild(child);

            Assert.That(child.Parent, Is.SameAs(parent));
            Assert.That(parent.Children.Count, Is.EqualTo(1));
        }

        [Test]
        public void AddChild_RejectsNull()
        {
            var parent = Node("p");
            Assert.Throws<System.ArgumentNullException>(() => parent.AddChild(null));
        }

        [Test]
        public void AddChild_RejectsSecondParent()
        {
            var a = Node("a", EchelonType.Company);
            var b = Node("b", EchelonType.Company);
            var child = Node("c");

            a.AddChild(child);
            Assert.Throws<System.InvalidOperationException>(() => b.AddChild(child));
        }

        [Test]
        public void AddChild_RejectsSelf()
        {
            var node = Node("n");
            Assert.Throws<System.InvalidOperationException>(() => node.AddChild(node));
        }

        [Test]
        public void AddChild_RejectsCycle()
        {
            var grandParent = Node("gp", EchelonType.Brigade);
            var parent = Node("p", EchelonType.Battalion);
            var child = Node("c", EchelonType.Company);

            grandParent.AddChild(parent);
            parent.AddChild(child);

            // محاولة جعل الجدّ ابنًا لحفيده
            Assert.Throws<System.InvalidOperationException>(() => child.AddChild(grandParent));
        }

        [Test]
        public void RemoveChild_ClearsParent()
        {
            var parent = Node("p", EchelonType.Company);
            var child = Node("c");
            parent.AddChild(child);

            Assert.IsTrue(parent.RemoveChild(child));
            Assert.IsNull(child.Parent);
            Assert.That(parent.Children.Count, Is.EqualTo(0));
        }

        [Test]
        public void RemoveChild_UnknownChild_ReturnsFalse()
        {
            var parent = Node("p");
            Assert.IsFalse(parent.RemoveChild(Node("other")));
            Assert.IsFalse(parent.RemoveChild(null));
        }

        [Test]
        public void Depth_IsCorrect()
        {
            var army = Node("a", EchelonType.Army);
            var brigade = Node("b", EchelonType.Brigade);
            var battalion = Node("c", EchelonType.Battalion);

            army.AddChild(brigade);
            brigade.AddChild(battalion);

            Assert.That(army.Depth, Is.EqualTo(0));
            Assert.That(battalion.Depth, Is.EqualTo(2));
        }

        [Test]
        public void TraverseDepthFirst_VisitsAllNodes()
        {
            var root = Node("r", EchelonType.Company);
            var a = Node("a");
            var b = Node("b");
            var a1 = Node("a1");

            root.AddChild(a);
            root.AddChild(b);
            a.AddChild(a1);

            Assert.That(root.NodeCountInTree, Is.EqualTo(4));
            Assert.That(root.TraverseDepthFirst().Count(), Is.EqualTo(4));
        }

        [Test]
        public void NodesAtEchelon_FiltersCorrectly()
        {
            var root = Node("r", EchelonType.Army);
            var bde = Node("b", EchelonType.Brigade);
            var plt1 = Node("p1", EchelonType.Platoon);
            var plt2 = Node("p2", EchelonType.Platoon);

            root.AddChild(bde);
            bde.AddChild(plt1);
            bde.AddChild(plt2);

            Assert.That(root.NodesAtEchelon(EchelonType.Platoon).Count(), Is.EqualTo(2));
            Assert.That(root.NodesAtEchelon(EchelonType.Brigade).Count(), Is.EqualTo(1));
            Assert.That(root.NodesAtEchelon(EchelonType.Corps).Count(), Is.EqualTo(0));
        }

        [Test]
        public void TotalPersonnelInTree_SumsLeavesOnly()
        {
            // عقدة قيادية (لها أبناء) لا تُحتسب قيمتها الخاصة — وإلا عُدّ الفرد مرتين
            var root = Node("r", EchelonType.Company);
            root.SetPersonnel(new PersonnelConfig(10, 10));

            var child = Node("c");
            child.SetPersonnel(new PersonnelConfig(20, 20));
            root.AddChild(child);

            Assert.That(root.TotalPersonnelInTree, Is.EqualTo(20));
        }

        [Test]
        public void TotalPersonnelInTree_LeafWithoutChildren_CountsItsOwn()
        {
            var leaf = Node("leaf");
            leaf.SetPersonnel(new PersonnelConfig(12, 9, wounded: 3));

            Assert.That(leaf.TotalPersonnelInTree, Is.EqualTo(12));
        }

        [Test]
        public void TotalPersonnelInTree_NestedLeaves_SumCorrectly()
        {
            var company = Node("co", EchelonType.Company);
            var squadA = Node("a", EchelonType.Squad);
            var squadB = Node("b", EchelonType.Squad);
            squadA.SetPersonnel(new PersonnelConfig(8, 8));
            squadB.SetPersonnel(new PersonnelConfig(12, 10, wounded: 2));

            company.AddChild(squadA);
            company.AddChild(squadB);

            Assert.That(company.TotalPersonnelInTree, Is.EqualTo(20));
        }

        [Test]
        public void AddWeapon_MergesSameWeapon()
        {
            var rifle = UnityEngine.ScriptableObject.CreateInstance<WeaponDefinition>();
            rifle.EditorConfigure("r", "R", "R", WeaponCategory.SmallArm, AmmoType.Ball,
                300f, 800f, 800f, 30f, 0.8f, 600f, 30, 2f, 0f, 4f, 0, true, 1960, "T");

            var node = Node("n");
            node.AddWeapon(new WeaponLoad(rifle, 10, 300));
            node.AddWeapon(new WeaponLoad(rifle, 5, 150));

            Assert.That(node.Weapons.Count, Is.EqualTo(1));
            Assert.That(node.Weapons[0].Count, Is.EqualTo(15));
            Assert.That(node.Weapons[0].Rounds, Is.EqualTo(450));

            UnityEngine.Object.DestroyImmediate(rifle);
        }

        [Test]
        public void SetState_ClampsValues()
        {
            var node = Node("n");
            node.SetState(morale: 150f, cohesion: 2f, supply: -20f, readiness: 55f, commsQuality: 0.5f);

            Assert.That(node.Morale, Is.EqualTo(100f));
            Assert.That(node.Cohesion, Is.EqualTo(1f));
            Assert.That(node.Supply, Is.EqualTo(0f));
            Assert.That(node.Readiness, Is.EqualTo(55f));
        }

        [Test]
        public void SetPersonnel_RejectsInvalid()
        {
            var node = Node("n");
            Assert.Throws<System.ArgumentException>(() => node.SetPersonnel(null));
        }

        [Test]
        public void ComputeBudgetCost_CountsLeavesOnly()
        {
            var template = UnityEngine.ScriptableObject.CreateInstance<UnitTemplate>();
            template.EditorConfigure("t", "T", "T", EchelonType.Platoon, UnitRole.Infantry,
                30, 0, TrainingLevel.Regular, 70f, 0.85f, 1.4f, MovementType.Foot, 1000f,
                200, true, false, 0f);

            var company = Node("co", EchelonType.Company);
            var p1 = Node("p1", template: template);
            var p2 = Node("p2", template: template);
            company.AddChild(p1);
            company.AddChild(p2);

            // 2 فصائل × 200 — العقدة القيادية (company) لا تُحتسب
            Assert.That(company.ComputeBudgetCost(), Is.EqualTo(400));

            UnityEngine.Object.DestroyImmediate(template);
        }

        [Test]
        public void IsValid_DetectsInvalidDescendant()
        {
            var root = Node("r", EchelonType.Company);
            var child = Node("c");
            var bad = new PersonnelConfig();
            SetField(bad, "_total", 10);
            SetField(bad, "_ready", 99);
            SetField(bad, "_enforceConsistency", false);
            child.SetPersonnel(bad);
            root.AddChild(child);

            Assert.IsFalse(root.IsValid(out string error));
            Assert.That(error, Does.Contain("Personnel"));
        }

        private static void SetField(object obj, string field, object value) =>
            obj.GetType().GetField(field,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(obj, value);
    }
}
