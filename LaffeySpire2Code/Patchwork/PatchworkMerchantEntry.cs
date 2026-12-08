using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Rooms;

namespace LaffeySpire2.LaffeySpire2Code.Patchwork;

public sealed class PatchworkMerchantEntry : MerchantEntry
{
	public const int BasePrice = PatchworkBalance.ShopBasePrice;
	public string ShopKey { get; }
	public override bool IsStocked => _player.RunState.CurrentRoom is MerchantRoom &&
		ShopKey == PatchworkActions.ShopKey(_player) &&
		!PatchworkBoard.Get(_player).PurchasedShops.Contains(ShopKey) &&
		PatchworkBoard.HasSpecialStock(PatchworkBoard.Get(_player));
	public PatchworkMerchantEntry(Player player) : base(player)
	{
		ShopKey = PatchworkActions.ShopKey(player);
		CalcCost();
	}
	public override void CalcCost() => _cost = BasePrice;
	protected override async Task<(bool, int)> OnTryPurchaseInternal(MerchantInventory? inventory, bool ignoreCost)
	{
		if (!IsStocked || inventory?.Player != _player)
			return (false, 0);

		int cost = ignoreCost ? 0 : Cost;
		PatchworkBoard.Modify(_player, state =>
		{
			state.PurchasedShops.Add(ShopKey);
			state.AvailablePieces.Add(0);
		});
		if (cost > 0)
			await PlayerCmd.LoseGold(cost, _player, GoldLossType.Spent);
		return (true, cost);
	}
	protected override void ClearAfterPurchase() { }
	// Preserve the finite one-per-shop / five-total stock, even with Courier.
	protected override void RestockAfterPurchase(MerchantInventory? inventory) { }
}
