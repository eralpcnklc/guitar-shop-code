using UnityEngine;
using Unity.Netcode;
using TMPro;
using GuitarShop.Items;


namespace GuitarShop.Shop
{
    /// <summary>
    /// Satış panosu son satislar. Ağ bileşeni.
    /// </summary>
    public class SalesBoard : NetworkBehaviour
    {
        [SerializeField] private CheckoutCounter checkoutCounter;
        [SerializeField] private TMP_Text salesText;

        [SerializeField] private ProductDatabase database;

        [SerializeField] private int maxRecords = 5;
        private readonly NetworkList<SaleRecord> _records = new NetworkList<SaleRecord>(null,NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public override void OnNetworkSpawn()
        {
            if (checkoutCounter == null) Debug.LogError("Checkout counter is not assigned.",this);
            _records.OnListChanged += OnRecordChanged;
            if (IsServer && checkoutCounter != null) 
            {
                checkoutCounter.SaleCompleted += OnSaleCompleted; 
                _records.Clear();
            }
            UpdateSalesText();
            

   
        }
        public override void OnNetworkDespawn()
        {
            salesText.text = "";
            _records.OnListChanged -= OnRecordChanged;
            if (IsServer && checkoutCounter != null) checkoutCounter.SaleCompleted -= OnSaleCompleted; 
            
  
                 
        }

        private void OnSaleCompleted(SaleRecord record)
        {
            _records.Add(record);
            if (_records.Count > maxRecords)
            {
                _records.RemoveAt(0);
            }
        }

        private void OnRecordChanged(NetworkListEvent<SaleRecord> changeEvent)
        {
            UpdateSalesText();
        }

        private void UpdateSalesText()
        {
            string result ="";
            for (int i = _records.Count - 1; i >= 0; i--)
            {
                SaleRecord saleRecord = _records[i];
                var product = database.Get(saleRecord.productId);
                var productName = product != null ? product.DisplayName : "?";
                result += $"{productName} - {saleRecord.price} $\n";
            }
            salesText.text = result;
        }


    }


    
    
}

