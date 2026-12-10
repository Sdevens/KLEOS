using System;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Economy
{
    /// <summary>
    /// A player's credits, and buying and selling. Only the host changes the number and does the trading; the
    /// owner's screen asks with RPCs. Credits carry over between trials and are not dropped on death.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerCredits : NetworkBehaviour
    {
        [Tooltip("Credits everyone starts a round with.")]
        [SerializeField, Min(0)] private int _startingCredits;
        [Tooltip("How close to the merchant's stall a trade must be, in meters (the host allows a little extra).")]
        [SerializeField, Min(1f)] private float _tradeRange = 6f;

        private readonly NetworkVariable<int> _credits = new NetworkVariable<int>();
        private PlayerInventory _inventory;
        private PlayerIdentity _identity;

        /// <summary>The person at this screen, or null.</summary>
        public static PlayerCredits Local { get; private set; }

        public int Credits => _credits.Value;

        /// <summary>Raised on every computer when the number changes: new total and the change.</summary>
        public event Action<int, int> Changed;

        /// <summary>Owner's screen only: the result of the last trade ("Bought ...", "Not enough credits").</summary>
        public event Action<string, bool> TradeResult;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _identity = GetComponent<PlayerIdentity>();
        }

        public override void OnNetworkSpawn()
        {
            _credits.OnValueChanged += HandleChanged;
            if (IsServer)
            {
                _credits.Value = _startingCredits;
            }

            if (IsOwner && !_identity.IsBot)
            {
                Local = this;
            }
        }

        public override void OnNetworkDespawn()
        {
            _credits.OnValueChanged -= HandleChanged;
            if (Local == this)
            {
                Local = null;
            }
        }

        private void HandleChanged(int previous, int current)
        {
            Changed?.Invoke(current, current - previous);
        }

        // ---------- Host only ----------

        /// <summary>Host only: gives credits.</summary>
        public void ServerAdd(int amount, string reason)
        {
            if (IsServer && amount > 0)
            {
                _credits.Value += amount;
                SurvivalGame.Stats.MatchStats.RecordEarned(_identity, amount);
            }
        }

        /// <summary>Host only: takes credits if there are enough.</summary>
        public bool ServerTrySpend(int amount)
        {
            if (!IsServer || amount < 0 || _credits.Value < amount)
            {
                return false;
            }

            _credits.Value -= amount;
            return true;
        }

        /// <summary>Host only: everyone goes back to the starting amount (new round).</summary>
        public static void ServerResetAll()
        {
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                PlayerCredits credits = player.GetComponent<PlayerCredits>();
                if (credits != null && credits.IsServer && credits.IsSpawned)
                {
                    credits._credits.Value = credits._startingCredits;
                }
            }
        }

        /// <summary>Host only: buys one offer from a tunnel's merchant. Returns a message for the buyer.</summary>
        public bool ServerBuy(Tunnel tunnel, int offerIndex, out string message)
        {
            message = string.Empty;
            if (!CanTradeWith(tunnel, out message))
            {
                return false;
            }

            var offers = tunnel.GetOffers(_inventory.Database);
            if (offerIndex < 0 || offerIndex >= offers.Count)
            {
                message = "That is gone.";
                return false;
            }

            ShopCatalog.Offer offer = offers[offerIndex];
            if (_credits.Value < offer.Price)
            {
                message = "Not enough credits.";
                return false;
            }

            if (offer.Item.Type == ItemType.Blessing)
            {
                PlayerMagic magic = GetComponent<PlayerMagic>();
                if (magic == null || magic.Favor >= 5)
                {
                    message = "Your Favor is already at its highest.";
                    return false;
                }

                _credits.Value -= offer.Price;
                SurvivalGame.Stats.MatchStats.RecordPurchase(_identity, offer.Item.DisplayName, 1, offer.Price);
                magic.ServerAddFavor(1);
                message = $"The gods smile on you. Favor {magic.Favor}";
                return true;
            }

            _credits.Value -= offer.Price;
            SurvivalGame.Stats.MatchStats.RecordPurchase(_identity, offer.Item.DisplayName, offer.Amount, offer.Price);
            _inventory.Add(offer.Item, offer.Amount);
            _inventory.ShowPickup(offer.Item, tunnel.StallTransform.position);
            message = offer.Amount > 1 ? $"Bought {offer.Item.DisplayName} x{offer.Amount}" : $"Bought {offer.Item.DisplayName}";
            return true;
        }

        /// <summary>Host only: sells items from the pouch or a loadout slot.</summary>
        public bool ServerSell(Tunnel tunnel, bool fromSlot, int index, int count, out string message)
        {
            if (!CanTradeWith(tunnel, out message))
            {
                return false;
            }

            ItemStack stack = fromSlot ? _inventory.GetSlot(index) : _inventory.GetPouchStack(index);
            ItemDefinition item = _inventory.Database.Get(stack.ItemId);
            count = Mathf.Min(count, stack.Count);
            if (item == null || stack.IsEmpty || count <= 0)
            {
                message = "Nothing to sell there.";
                return false;
            }

            bool removed = fromSlot ? _inventory.TryRemoveFromSlot(index, count) : _inventory.TryRemove(item, count);
            if (!removed)
            {
                message = "Nothing to sell there.";
                return false;
            }

            int pay = ShopCatalog.SellPrice(item) * count;
            _credits.Value += pay;
            message = $"Sold {item.DisplayName}{(count > 1 ? " x" + count : string.Empty)} for {pay}";
            return true;
        }

        private bool CanTradeWith(Tunnel tunnel, out string message)
        {
            message = string.Empty;
            if (!IsServer || tunnel == null || !tunnel.MerchantOpen)
            {
                message = "The merchant is not here.";
                return false;
            }

            Vector3 offset = tunnel.StallTransform.position - _inventory.Position;
            float reach = _tradeRange + 2f;
            if (offset.sqrMagnitude > reach * reach)
            {
                message = "Too far from the merchant.";
                return false;
            }

            return true;
        }

        // ---------- From the owner's screen ----------

        /// <summary>Owner's screen: buy offer number `offerIndex` from this tunnel's merchant.</summary>
        public void RequestBuy(Tunnel tunnel, int offerIndex)
        {
            if (IsOwner && tunnel != null)
            {
                BuyRpc(tunnel.NetworkObject, offerIndex);
            }
        }

        /// <summary>Owner's screen: sell from the pouch (or a loadout slot).</summary>
        public void RequestSell(Tunnel tunnel, bool fromSlot, int index, int count)
        {
            if (IsOwner && tunnel != null)
            {
                SellRpc(tunnel.NetworkObject, fromSlot, index, count);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BuyRpc(NetworkObjectReference tunnelReference, int offerIndex)
        {
            Tunnel tunnel = null;
            if (tunnelReference.TryGet(out NetworkObject target))
            {
                target.TryGetComponent(out tunnel);
            }

            bool ok = ServerBuy(tunnel, offerIndex, out string message);
            ResultRpc(message, ok);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SellRpc(NetworkObjectReference tunnelReference, bool fromSlot, int index, int count)
        {
            Tunnel tunnel = null;
            if (tunnelReference.TryGet(out NetworkObject target))
            {
                target.TryGetComponent(out tunnel);
            }

            bool ok = ServerSell(tunnel, fromSlot, index, count, out string message);
            ResultRpc(message, ok);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ResultRpc(string message, bool ok)
        {
            TradeResult?.Invoke(message, ok);
        }
    }
}
