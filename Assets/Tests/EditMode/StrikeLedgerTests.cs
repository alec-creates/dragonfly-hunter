using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class StrikeLedgerTests
    {
        [Test]
        public void ALateCatch_CountsForTheStrikeThatMadeIt_NotTheOneLaunchedSince()
        {
            var ledger = new StrikeLedger();
            object rivals = new object();
            object first = new object();
            object second = new object();
            object third = new object();

            ledger.Launch();
            ledger.Close(rivals);
            ledger.Close(first);
            ledger.Close(second);
            ledger.Launch();
            ledger.Close(third);

            // The host answers only now, and gave the first fly to somebody else.
            bool IsLost(object prey) => prey == rivals;
            Assert.IsTrue(ledger.Confirm(true, IsLost), "The first strike landed.");
            Assert.IsFalse(ledger.Confirm(true, IsLost), "Its other fly does not land it again, nor land the second strike.");
            Assert.IsTrue(ledger.Confirm(true, IsLost), "The second strike landed too.");
        }
    }
}
