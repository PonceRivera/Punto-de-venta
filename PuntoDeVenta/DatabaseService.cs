using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using System.IO;

namespace PuntoDeVenta
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService()
        {
            string dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ventas.db");
            _connectionString = $"Data Source={dbPath}";
            InicializarBaseDeDatos();
        }

        private void InicializarBaseDeDatos()
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = @"
                CREATE TABLE IF NOT EXISTS Ventas (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Fecha TEXT NOT NULL,
                    Total REAL NOT NULL,
                    MontoPagado REAL NOT NULL,
                    Cambio REAL NOT NULL,
                    MetodoPago TEXT
                );

                CREATE TABLE IF NOT EXISTS DetalleVenta (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    VentaId INTEGER NOT NULL,
                    ProductoCodigo TEXT NOT NULL,
                    ProductoNombre TEXT NOT NULL,
                    PrecioUnitario REAL NOT NULL,
                    Cantidad INTEGER NOT NULL,
                    FOREIGN KEY (VentaId) REFERENCES Ventas(Id)
                );
            ";
            command.ExecuteNonQuery();

            // Migración: Agregar columna MetodoPago si no existe
            AgregarColumnaMetodoPagoSiNoExiste(connection);
        }

        private void AgregarColumnaMetodoPagoSiNoExiste(SqliteConnection connection)
        {
            var checkCommand = connection.CreateCommand();
            checkCommand.CommandText = "PRAGMA table_info(Ventas)";
            
            bool columnaExiste = false;
            using (var reader = checkCommand.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (reader.GetString(1) == "MetodoPago")
                    {
                        columnaExiste = true;
                        break;
                    }
                }
            }

            if (!columnaExiste)
            {
                var alterCommand = connection.CreateCommand();
                alterCommand.CommandText = "ALTER TABLE Ventas ADD COLUMN MetodoPago TEXT DEFAULT 'Efectivo'";
                alterCommand.ExecuteNonQuery();
            }
        }

        public long GuardarVenta(decimal total, decimal montoPagado, decimal cambio, List<Producto> productos, string metodoPago)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var transaction = connection.BeginTransaction();

            try
            {
                // Insertar venta
                var ventaCommand = connection.CreateCommand();
                ventaCommand.CommandText = @"
                    INSERT INTO Ventas (Fecha, Total, MontoPagado, Cambio, MetodoPago)
                    VALUES ($fecha, $total, $montoPagado, $cambio, $metodoPago);
                    SELECT last_insert_rowid();
                ";
                ventaCommand.Parameters.AddWithValue("$fecha", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                ventaCommand.Parameters.AddWithValue("$total", (double)total);
                ventaCommand.Parameters.AddWithValue("$montoPagado", (double)montoPagado);
                ventaCommand.Parameters.AddWithValue("$cambio", (double)cambio);
                ventaCommand.Parameters.AddWithValue("$metodoPago", metodoPago);

                long ventaId = (long)ventaCommand.ExecuteScalar()!;

                // Insertar detalles
                foreach (var producto in productos)
                {
                    var detalleCommand = connection.CreateCommand();
                    detalleCommand.CommandText = @"
                        INSERT INTO DetalleVenta (VentaId, ProductoCodigo, ProductoNombre, PrecioUnitario, Cantidad)
                        VALUES ($ventaId, $codigo, $nombre, $precio, $cantidad);
                    ";
                    detalleCommand.Parameters.AddWithValue("$ventaId", ventaId);
                    detalleCommand.Parameters.AddWithValue("$codigo", producto.CodigoDeBarras);
                    detalleCommand.Parameters.AddWithValue("$nombre", producto.Nombre);
                    detalleCommand.Parameters.AddWithValue("$precio", (double)producto.Precio);
                    detalleCommand.Parameters.AddWithValue("$cantidad", 1);

                    detalleCommand.ExecuteNonQuery();
                }

                transaction.Commit();
                return ventaId;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }
}
