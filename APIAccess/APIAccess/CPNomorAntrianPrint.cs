//START CPNOMORANTRIAN - Yonathan 04122026
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;

namespace APIAccess
{
    /// <summary>
    /// Queue number (nomor antrian) slip + Food Prep Slip printing.
    /// Shared by TransactionTriggers (new transaction) and Show Journal (reprint).
    /// </summary>
    public static class CPNomorAntrianPrint
    {
        public const int SLIP_WIDTH = 32; // 58mm paper

        public class KitLine
        {
            public decimal Qty { get; set; }
            public string Name { get; set; }
        }

        #region DB

        /// <summary>True if the item is a Retail Kit (ax.RETAILKIT product master).</summary>
        public static bool IsKitItem(SqlConnection connection, string itemId, string dataAreaId)
        {
            string query = @"SELECT COUNT(1)
                             FROM ax.RETAILKIT K
                             INNER JOIN ax.INVENTTABLE I ON I.PRODUCT = K.PRODUCTMASTER
                             WHERE I.ITEMID = @ITEMID AND I.DATAAREAID = @DATAAREAID";
            try
            {
                if (connection.State != ConnectionState.Open)
                {
                    connection.Open();
                }

                using (SqlCommand cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@ITEMID", itemId);
                    cmd.Parameters.AddWithValue("@DATAAREAID", dataAreaId);
                    return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                }
            }
            finally
            {
                if (connection.State != ConnectionState.Closed)
                {
                    connection.Close();
                }
            }
        }

        /// <summary>Stored queue number of the transaction (ax.CPRETAILTRANSACTIONTABLEEXT.CP_ANTRIAN); 0 if none.</summary>
        public static int GetNomorAntrianLocal(SqlConnection connection, string transactionId, string storeId, string terminalId, string dataAreaId)
        {
            string query = @"SELECT TOP 1 CP_ANTRIAN FROM ax.CPRETAILTRANSACTIONTABLEEXT
                             WHERE TRANSACTIONID = @TRANSACTIONID AND STORE = @STORE
                               AND TERMINAL = @TERMINAL AND DATAAREAID = @DATAAREAID";
            try
            {
                if (connection.State != ConnectionState.Open)
                {
                    connection.Open();
                }

                using (SqlCommand cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@TRANSACTIONID", transactionId);
                    cmd.Parameters.AddWithValue("@STORE", storeId);
                    cmd.Parameters.AddWithValue("@TERMINAL", terminalId);
                    cmd.Parameters.AddWithValue("@DATAAREAID", dataAreaId);
                    object value = cmd.ExecuteScalar();
                    return (value == null || value == DBNull.Value) ? 0 : Convert.ToInt32(value);
                }
            }
            finally
            {
                if (connection.State != ConnectionState.Closed)
                {
                    connection.Close();
                }
            }
        }

        #endregion

        #region Print

        /// <summary>Prints the queue number slip, then the Food Prep Slip (one cut each).</summary>
        /// <param name="oposPrint">Used for non-Windows (OPOS) printers: Application.Services.Peripherals.Printer.PrintReceipt.</param>
        public static void PrintAll(int nomor, DateTime transDateTime, List<KitLine> kitLines, Action<string> oposPrint)
        {
            PrintNomorAntrianSlip(nomor, oposPrint);
            PrintFoodPrepSlip(nomor, transDateTime, kitLines, oposPrint);
        }

        private static bool IsWindowsPrinter()
        {
            return string.Equals(LSRetailPosis.Settings.HardwareProfiles.Printer.DeviceType.ToString(), "Windows", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Queue number ticket: title and a large number, one print job (= one cut).</summary>
        private static void PrintNomorAntrianSlip(int nomor, Action<string> oposPrint)
        {
            string number = nomor.ToString(CultureInfo.InvariantCulture);

            if (!IsWindowsPrinter())
            {
                // OPOS: double size bold; |1C closes the size marker
                oposPrint(
                    "ESC|2CNOMOR ANTRIANESC|1C" + Environment.NewLine + Environment.NewLine +
                    "ESC|4C" + number + "ESC|1C" + Environment.NewLine + Environment.NewLine);
                return;
            }

            PrintWindows(delegate(PrintPageEventArgs e)
            {
                float width = e.MarginBounds.Width > 0 ? e.MarginBounds.Width : e.PageBounds.Width;
                float y = e.MarginBounds.Top + 10;
                using (StringFormat left = new StringFormat())
                using (Font titleFont = new Font("Arial", 14, FontStyle.Bold))
                using (Font numberFont = new Font("Arial", 20, FontStyle.Bold))
                {
                    left.Alignment = StringAlignment.Near; // left-aligned so it stays inside narrow paper
                    e.Graphics.DrawString("NOMOR ANTRIAN", titleFont, Brushes.Black, new RectangleF(e.MarginBounds.Left, y, width, titleFont.GetHeight(e.Graphics) + 4), left);
                    y += titleFont.GetHeight(e.Graphics) + 10;

                    // center the number under the title text
                    float titleWidth = e.Graphics.MeasureString("NOMOR ANTRIAN", titleFont).Width;
                    using (StringFormat numberFormat = new StringFormat())
                    {
                        numberFormat.Alignment = StringAlignment.Center;
                        e.Graphics.DrawString(number, numberFont, Brushes.Black, new RectangleF(e.MarginBounds.Left, y, titleWidth, numberFont.GetHeight(e.Graphics) + 4), numberFormat);
                    }
                    y += numberFont.GetHeight(e.Graphics) + 20;
                    e.Graphics.DrawString(" ", titleFont, Brushes.Black, e.MarginBounds.Left, y); // bottom spacing before cut
                }
            });
        }

        /// <summary>Food Prep Slip: KIT lines only, monospace so separators match the text width.</summary>
        private static void PrintFoodPrepSlip(int nomor, DateTime transDateTime, List<KitLine> kitLines, Action<string> oposPrint)
        {
            List<string> lines = BuildFoodPrepSlipLines(nomor, transDateTime, kitLines);

            if (!IsWindowsPrinter())
            {
                oposPrint(string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine);
                return;
            }

            PrintWindows(delegate(PrintPageEventArgs e)
            {
                float widthHundredths = e.MarginBounds.Width > 0 ? e.MarginBounds.Width : e.PageBounds.Width;
                // Courier New advance width = 0.6 em; fit SLIP_WIDTH characters in the printable width (1/100 inch -> points)
                float fontSize = Math.Min(10f, (widthHundredths * 0.72f) / (0.6f * SLIP_WIDTH));
                using (Font font = new Font("Courier New", fontSize, FontStyle.Regular))
                using (Font titleFont = new Font("Courier New", fontSize, FontStyle.Bold))
                {
                    float y = e.MarginBounds.Top + 5;
                    float lineHeight = font.GetHeight(e.Graphics);
                    for (int i = 0; i < lines.Count; i++)
                    {
                        e.Graphics.DrawString(lines[i], i <= 1 ? titleFont : font, Brushes.Black, e.MarginBounds.Left, y);
                        y += lineHeight;
                    }
                }
            });
        }

        private static List<string> BuildFoodPrepSlipLines(int nomor, DateTime transDateTime, List<KitLine> kitLines)
        {
            string separator = new string('-', SLIP_WIDTH);
            string left = "Q : " + nomor.ToString(CultureInfo.InvariantCulture);
            string right = transDateTime.ToString("dd/MM/yy HH:mm", CultureInfo.InvariantCulture);

            List<string> lines = new List<string>();
            lines.Add(Center("FOOD PREP SLIP"));
            lines.Add(left + right.PadLeft(Math.Max(1, SLIP_WIDTH - left.Length)));
            lines.Add(separator);

            decimal total = 0;
            foreach (KitLine line in kitLines)
            {
                string prefix = line.Qty.ToString("0.##", CultureInfo.InvariantCulture) + "x ";
                lines.AddRange(Wrap(prefix + line.Name, SLIP_WIDTH, new string(' ', prefix.Length)));
                total += line.Qty;
            }

            lines.Add(separator);
            lines.Add("TOTAL ITEMS: " + total.ToString("0.##", CultureInfo.InvariantCulture));
            return lines;
        }

        /// <summary>Word-wrap text to width; continuation lines get the indent.</summary>
        private static List<string> Wrap(string text, int width, string indent)
        {
            List<string> result = new List<string>();
            string current = string.Empty;
            foreach (string word in (text ?? string.Empty).Split(' '))
            {
                string candidate = current.Length == 0 ? word : current + " " + word;
                if (candidate.Length <= width || current.Trim().Length == 0)
                {
                    current = candidate;
                }
                else
                {
                    result.Add(current);
                    current = indent + word;
                }
            }
            if (current.Length > 0)
            {
                result.Add(current);
            }
            return result;
        }

        private static void PrintWindows(Action<PrintPageEventArgs> draw)
        {
            using (PrintDocument doc = new PrintDocument())
            {
                doc.PrinterSettings.PrinterName = LSRetailPosis.Settings.HardwareProfiles.Printer.DeviceName;
                doc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
                doc.PrintPage += delegate(object sender, PrintPageEventArgs e)
                {
                    draw(e);
                    e.HasMorePages = false;
                };
                doc.Print();
            }
        }

        private static string Center(string text)
        {
            int pad = Math.Max(0, (SLIP_WIDTH - text.Length) / 2);
            return new string(' ', pad) + text;
        }

        #endregion
    }
}
//END
