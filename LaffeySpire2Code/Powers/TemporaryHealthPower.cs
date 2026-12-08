using MegaCrit.Sts2.Core.Entities.Powers;

namespace LaffeySpire2.LaffeySpire2Code.Powers;

public sealed class TemporaryHealthPower : LaffeyPowerModel
{
	public override PowerType Type => PowerType.Buff;
	public override PowerStackType StackType => PowerStackType.Counter;

	public void Consume(int amount)
	{
		if (amount <= 0)
			return;

		Flash();
		SetAmount(Math.Max(0, Amount - amount));
		if (ShouldRemoveDueToAmount())
			RemoveInternal();
	}
}
