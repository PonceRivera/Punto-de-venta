using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PuntoDeVenta
{
    public partial class MainWindow : Window
    {
        private List<Producto> _productos = null!;
        private List<Producto> _ventaActual;
        private string _nombreProductoManualPendiente = string.Empty;
        private DatabaseService _database;
        private string _metodoPagoSeleccionado = "";

        public MainWindow()
        {
            InitializeComponent();
            _database = new DatabaseService();
            InicializarProductos();
            InicializarFavoritos();
            _ventaActual = new List<Producto>();
            CodigoDeBarrasTextBox.Focus();
        }

        private void InicializarFavoritos()
        {
            // Lista de palabras clave para buscar productos "populares"
            string[] favoritosBusqueda = { "Bolillo", "Coca-Cola", "Hielo", "Tortillas", "Recarga", "Sabritas", "Agua", "Huevo", "Leche" };
            
            foreach (var termino in favoritosBusqueda)
            {
                var producto = _productos.FirstOrDefault(p => p.Nombre.Contains(termino, StringComparison.OrdinalIgnoreCase));
                
                if (producto != null)
                {
                    CrearBotonFavorito(producto);
                }
            }
        }

        private void CrearBotonFavorito(Producto producto)
        {
            Button btn = new Button
            {
                Content = producto.Nombre, // O un texto más corto si prefieres
                Width = 130,
                Height = 80,
                Margin = new Thickness(5),
                Background = System.Windows.Media.Brushes.White,
                BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(200, 200, 200)),
                BorderThickness = new Thickness(1),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            
            // Efecto Hover simple (opcional, WPF lo maneja basico por defecto)
            
            TextBlock tb = new TextBlock 
            { 
                Text = producto.Nombre, 
                TextWrapping = TextWrapping.Wrap, 
                TextAlignment = TextAlignment.Center 
            };
            btn.Content = tb;

            btn.Click += (s, e) => 
            {
                AgregarProductoAVenta(producto);
            };

            FavoritosPanel.Children.Add(btn);
        }

        private void InicializarProductos()
        {
            _productos = new List<Producto>();
            string rutaArchivo = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "productos_db.csv");
            
            // Buscar tambien en la carpeta del proyecto si no esta en bin
            if (!System.IO.File.Exists(rutaArchivo))
            {
                string proyectoDir = System.IO.Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory)?.Parent?.Parent?.Parent?.FullName ?? "";
                string rutaProyecto = System.IO.Path.Combine(proyectoDir, "productos_db.csv");
                if (System.IO.File.Exists(rutaProyecto))
                {
                    rutaArchivo = rutaProyecto;
                }
            }

            if (System.IO.File.Exists(rutaArchivo))
            {
                try
                {
                    var lineas = System.IO.File.ReadAllLines(rutaArchivo);
                    // Saltar la cabecera si existe
                    foreach (var linea in lineas.Skip(1))
                    {
                        var partes = linea.Split(',');
                        if (partes.Length >= 3)
                        {
                            if (decimal.TryParse(partes[2], NumberStyles.Any, CultureInfo.InvariantCulture, out decimal precio))
                            {
                                _productos.Add(new Producto 
                                { 
                                    CodigoDeBarras = partes[0].Trim(), 
                                    Nombre = partes[1].Trim(), 
                                    Precio = precio 
                                });
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error al cargar productos: {ex.Message}");
                }
            }

            // Si no se cargó nada o falló, usar datos de prueba
            if (_productos.Count == 0)
            {
                _productos = new List<Producto>
                {
                    new Producto { CodigoDeBarras = "7501055300073", Nombre = "Coca-Cola 600ml", Precio = 18.50m },
                    new Producto { CodigoDeBarras = "7501000620392", Nombre = "Sabritas Original 45g", Precio = 15.00m },
                    new Producto { CodigoDeBarras = "7501052401959", Nombre = "Gansito 50g", Precio = 13.00m },
                    new Producto { CodigoDeBarras = "7501030469002", Nombre = "Agua Ciel 1L", Precio = 12.50m },
                    new Producto { CodigoDeBarras = "7501003349013", Nombre = "Galletas Emperador Chocolate 109g", Precio = 17.00m }
                };
            }
        }

        private void CodigoDeBarrasTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                string codigo = CodigoDeBarrasTextBox.Text.Trim();
                var producto = _productos.FirstOrDefault(p => p.CodigoDeBarras == codigo);

                if (producto != null)
                {
                    AgregarProductoAVenta(producto);
                    CodigoDeBarrasTextBox.Clear();
                }
                else
                {
                    MessageBox.Show("Producto no encontrado.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BuscarProductoTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                string busqueda = BuscarProductoTextBox.Text.Trim();
                if (string.IsNullOrWhiteSpace(busqueda)) return;

                var productosEncontrados = _productos.Where(p => p.Nombre.ToLower().Contains(busqueda.ToLower())).ToList();

                if (productosEncontrados.Count == 1)
                {
                    AgregarProductoAVenta(productosEncontrados[0]);
                    BuscarProductoTextBox.Clear();
                }
                else if (productosEncontrados.Count > 1)
                {
                    MessageBox.Show("Se encontraron varios productos. Por favor, sea más específico.", "Búsqueda Ambigua", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    // PRODUCTO NO ENCONTRADO -> ABRIR MODAL
                    _nombreProductoManualPendiente = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(busqueda.ToLower());
                    MostrarModalPrecio(_nombreProductoManualPendiente);
                }
            }
        }

        // --- LÓGICA DEL MODAL ---
        private void MostrarModalPrecio(string nombreProducto)
        {
            ModalNombreProducto.Text = nombreProducto;
            ModalPrecioTextBox.Text = "";
            ModalPanel.Visibility = Visibility.Visible;
            ModalPrecioTextBox.Focus();
        }

        private void OcultarModal()
        {
            ModalPanel.Visibility = Visibility.Collapsed;
            BuscarProductoTextBox.Clear();
            BuscarProductoTextBox.Focus();
        }

        private void ModalCancelar_Click(object sender, RoutedEventArgs e)
        {
            OcultarModal();
        }

        private void ModalAgregar_Click(object sender, RoutedEventArgs e)
        {
            ConfirmarProductoManual();
        }

        private void ModalPrecioTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ConfirmarProductoManual();
            }
            else if (e.Key == Key.Escape)
            {
                OcultarModal();
            }
        }

        private void ConfirmarProductoManual()
        {
            if (decimal.TryParse(ModalPrecioTextBox.Text, out decimal precio))
            {
                var nuevoProducto = new Producto
                {
                    CodigoDeBarras = "MANUAL",
                    Nombre = _nombreProductoManualPendiente,
                    Precio = precio
                };

                AgregarProductoAVenta(nuevoProducto);
                OcultarModal();
            }
            else
            {
                MessageBox.Show("Por favor, ingrese un precio válido (números).", "Precio Inválido", MessageBoxButton.OK, MessageBoxImage.Warning);
                ModalPrecioTextBox.SelectAll();
                ModalPrecioTextBox.Focus();
            }
        }
        // -----------------------

        private void AgregarProductoAVenta(Producto producto)
        {
            _ventaActual.Add(producto);
            VentaListView.Items.Add(producto);
            ActualizarTotal();
        }

        private void PagarButton_Click(object sender, RoutedEventArgs e)
        {
            if(_ventaActual.Count == 0)
            {
                MessageBox.Show("No hay productos en la venta.", "Venta Vacía", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            // Mostrar modal de pago
            decimal total = CalcularTotal();
            ModalPagoTotal.Text = total.ToString("C", new CultureInfo("es-MX"));
            
            // Reset estado
            _metodoPagoSeleccionado = "";
            PanelEfectivo.Visibility = Visibility.Collapsed;
            PanelTarjeta.Visibility = Visibility.Collapsed;
            ModalPagoMonto.Text = "";
            ModalPagoCambio.Text = "$0.00";
            ModalPagoConfirmar.IsEnabled = false;
            BtnEfectivo.Opacity = 1.0;
            BtnTarjeta.Opacity = 1.0;
            
            ModalPago.Visibility = Visibility.Visible;
        }

        // --- LÓGICA DE SELECCIÓN DE MÉTODO DE PAGO ---
        private void BtnEfectivo_Click(object sender, RoutedEventArgs e)
        {
            _metodoPagoSeleccionado = "Efectivo";
            PanelEfectivo.Visibility = Visibility.Visible;
            PanelTarjeta.Visibility = Visibility.Collapsed;
            ModalPagoConfirmar.IsEnabled = false;
            BtnEfectivo.Opacity = 1.0;
            BtnTarjeta.Opacity = 0.5;
            ModalPagoMonto.Focus();
        }

        private void BtnTarjeta_Click(object sender, RoutedEventArgs e)
        {
            _metodoPagoSeleccionado = "Tarjeta";
            PanelEfectivo.Visibility = Visibility.Collapsed;
            PanelTarjeta.Visibility = Visibility.Visible;
            ModalPagoConfirmar.IsEnabled = true;
            BtnEfectivo.Opacity = 0.5;
            BtnTarjeta.Opacity = 1.0;
        }

        // --- LÓGICA DEL MODAL DE PAGO (EFECTIVO) ---
        private void ModalPagoMonto_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_metodoPagoSeleccionado == "Efectivo")
            {
                CalcularCambioPago();
            }
        }

        private void ModalPagoMonto_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ConfirmarPago();
            }
            else if (e.Key == Key.Escape)
            {
                CerrarModalPago();
            }
        }

        private void ModalPagoCancelar_Click(object sender, RoutedEventArgs e)
        {
            CerrarModalPago();
        }

        private void ModalPagoConfirmar_Click(object sender, RoutedEventArgs e)
        {
            ConfirmarPago();
        }

        private void CalcularCambioPago()
        {
            if (decimal.TryParse(ModalPagoMonto.Text, out decimal montoPagado))
            {
                decimal total = CalcularTotal();
                decimal cambio = montoPagado - total;
                
                if (cambio >= 0)
                {
                    ModalPagoCambio.Text = cambio.ToString("C", new CultureInfo("es-MX"));
                    ModalPagoConfirmar.IsEnabled = true;
                }
                else
                {
                    ModalPagoCambio.Text = "Insuficiente";
                    ModalPagoConfirmar.IsEnabled = false;
                }
            }
            else
            {
                ModalPagoCambio.Text = "$0.00";
                ModalPagoConfirmar.IsEnabled = false;
            }
        }

        private void ConfirmarPago()
        {
            if (string.IsNullOrEmpty(_metodoPagoSeleccionado))
            {
                MessageBox.Show("Por favor, seleccione un método de pago.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            decimal total = CalcularTotal();
            decimal montoPagado = total;
            decimal cambio = 0;

            if (_metodoPagoSeleccionado == "Efectivo")
            {
                if (!decimal.TryParse(ModalPagoMonto.Text, out montoPagado))
                {
                    MessageBox.Show("Por favor, ingrese un monto válido.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (montoPagado < total)
                {
                    MessageBox.Show($"El monto recibido es insuficiente. Faltan {(total - montoPagado).ToString("C", new CultureInfo("es-MX"))}", "Pago Insuficiente", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                cambio = montoPagado - total;
            }
            // Para tarjeta, montoPagado = total y cambio = 0 (ya inicializados)

            try
            {
                // Guardar en base de datos
                long ventaId = _database.GuardarVenta(total, montoPagado, cambio, _ventaActual, _metodoPagoSeleccionado);
                
                string mensaje = $"✅ Venta #{ventaId} registrada\n\nTotal: {total.ToString("C", new CultureInfo("es-MX"))}\nMétodo: {_metodoPagoSeleccionado}";
                
                if (_metodoPagoSeleccionado == "Efectivo")
                {
                    mensaje += $"\nRecibido: {montoPagado.ToString("C", new CultureInfo("es-MX"))}\nCambio: {cambio.ToString("C", new CultureInfo("es-MX"))}";
                }
                
                MessageBox.Show(mensaje, "Venta Exitosa", MessageBoxButton.OK, MessageBoxImage.Information);
                
                CerrarModalPago();
                LimpiarVenta();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al guardar la venta: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CerrarModalPago()
        {
            ModalPago.Visibility = Visibility.Collapsed;
            CodigoDeBarrasTextBox.Focus();
        }
        // ------------------------------

        private void LimpiarButton_Click(object sender, RoutedEventArgs e)
        {
            LimpiarVenta();
        }

        private void LimpiarVenta()
        {
            _ventaActual.Clear();
            VentaListView.Items.Clear();
            ActualizarTotal();
            CodigoDeBarrasTextBox.Focus();
        }

        private void ActualizarTotal()
        {
            decimal total = CalcularTotal();
            TotalTextBlock.Text = $"Total: {total.ToString("C", new CultureInfo("es-MX"))}";
        }

        private decimal CalcularTotal()
        {
            return _ventaActual.Sum(p => p.Precio);
        }
    }
}
