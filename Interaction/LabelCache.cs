namespace GuitarShop.Interaction
{
    /// Bir ipucu yazısını önbellekte tutar; sadece id veya adet değişince yeniden üretilmesini sağlar.
    public class LabelCache
    {
        private int _lastId = -1;
        private int _lastCount = -1;

        public string Text;

        public bool Changed(int id, int count)
        {
            if (Text != null && id == _lastId && count == _lastCount) return false;
            _lastId = id;
            _lastCount = count;
            return true;
        }
    }
}