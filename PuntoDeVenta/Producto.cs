namespace PuntoDeVenta
{
    public class Producto
    {
        public string CodigoDeBarras { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public decimal Precio { get; set; }
    }
}
