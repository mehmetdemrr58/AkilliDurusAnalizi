using System;
using System.Data;
using System.Data.SQLite;
using System.IO;

namespace AkilliDurusAnalizi
{
    public static class DatabaseHelper
    {
        private static readonly string dbPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "durus_analiz.db"
        );
        private static readonly string connectionString = $"Data Source={dbPath};Version=3;";

        public static SQLiteConnection GetConnection()
        {
            return new SQLiteConnection(connectionString);
        }

        public static void InitializeDatabase()
        {
            string klasor = Path.GetDirectoryName(dbPath);
            if (!string.IsNullOrWhiteSpace(klasor) && !Directory.Exists(klasor))
            {
                Directory.CreateDirectory(klasor);
            }

            if (!File.Exists(dbPath))
            {
                SQLiteConnection.CreateFile(dbPath);
            }

            using (var connection = GetConnection())
            {
                connection.Open();

                string createTablesQuery = @"
                    PRAGMA foreign_keys = ON;

                    CREATE TABLE IF NOT EXISTS KULLANICILAR (
                        kullanici_id INTEGER PRIMARY KEY AUTOINCREMENT,
                        ad_soyad TEXT NOT NULL,
                        eposta TEXT UNIQUE NOT NULL,
                        sifre_hash TEXT NOT NULL,
                        rol TEXT NOT NULL,
                        kayit_tarihi TEXT NOT NULL
                    );

                    CREATE TABLE IF NOT EXISTS KULLANICI_AYARLARI (
                        ayar_id INTEGER PRIMARY KEY AUTOINCREMENT,
                        kullanici_id INTEGER UNIQUE NOT NULL,
                        tolerans_esigi INTEGER NOT NULL,
                        sesli_uyari_aktif INTEGER NOT NULL,
                        bildirim_sikligi_sn INTEGER NOT NULL,
                        FOREIGN KEY (kullanici_id) REFERENCES KULLANICILAR(kullanici_id)
                    );

                    CREATE TABLE IF NOT EXISTS DURUS_ANALIZI (
                        analiz_id INTEGER PRIMARY KEY AUTOINCREMENT,
                        kullanici_id INTEGER NOT NULL,
                        oturum_baslangic TEXT NOT NULL,
                        oturum_bitis TEXT,
                        dogru_durus_suresi INTEGER NOT NULL,
                        bozuk_durus_suresi INTEGER NOT NULL,
                        FOREIGN KEY (kullanici_id) REFERENCES KULLANICILAR(kullanici_id)
                    );

                    CREATE TABLE IF NOT EXISTS UYARI_KAYITLARI (
                        uyari_id INTEGER PRIMARY KEY AUTOINCREMENT,
                        analiz_id INTEGER NOT NULL,
                        uyari_zamani TEXT NOT NULL,
                        uyari_tipi TEXT NOT NULL,
                        FOREIGN KEY (analiz_id) REFERENCES DURUS_ANALIZI(analiz_id)
                    );
                ";

                using (var command = new SQLiteCommand(createTablesQuery, connection))
                {
                    command.ExecuteNonQuery();
                }

                VarsayilanKullaniciyiSagla(connection);
            }
        }

        private static void VarsayilanKullaniciyiSagla(SQLiteConnection connection)
        {
            const string kontrolQuery = "SELECT COUNT(*) FROM KULLANICILAR;";
            using (var checkCmd = new SQLiteCommand(kontrolQuery, connection))
            {
                long count = Convert.ToInt64(checkCmd.ExecuteScalar());
                if (count > 0)
                    return;
            }

            const string insertKullaniciQuery = @"
                INSERT INTO KULLANICILAR (ad_soyad, eposta, sifre_hash, rol, kayit_tarihi)
                VALUES (@adSoyad, @eposta, @sifreHash, @rol, @kayitTarihi);
            ";

            using (var insertCmd = new SQLiteCommand(insertKullaniciQuery, connection))
            {
                insertCmd.Parameters.AddWithValue("@adSoyad", "Mehmet Demir");
                insertCmd.Parameters.AddWithValue("@eposta", "mehmet.demir@local.app");
                insertCmd.Parameters.AddWithValue("@sifreHash", "varsayilan_hash");
                insertCmd.Parameters.AddWithValue("@rol", "Kullanici");
                insertCmd.Parameters.AddWithValue("@kayitTarihi", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                insertCmd.ExecuteNonQuery();
            }
        }

        public static int KullaniciIdGetirVeyaOlustur(string adSoyad)
        {
            InitializeDatabase();

            string temizAd = string.IsNullOrWhiteSpace(adSoyad) ? "Mehmet Demir" : adSoyad.Trim();

            using (var connection = GetConnection())
            {
                connection.Open();

                const string selectQuery = "SELECT kullanici_id FROM KULLANICILAR WHERE ad_soyad = @adSoyad LIMIT 1;";
                using (var selectCmd = new SQLiteCommand(selectQuery, connection))
                {
                    selectCmd.Parameters.AddWithValue("@adSoyad", temizAd);
                    object result = selectCmd.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                        return Convert.ToInt32(result);
                }

                string guvenliEposta = $"user_{Guid.NewGuid().ToString("N").Substring(0, 8)}@local.app";
                const string insertQuery = @"
                    INSERT INTO KULLANICILAR (ad_soyad, eposta, sifre_hash, rol, kayit_tarihi)
                    VALUES (@adSoyad, @eposta, @sifreHash, @rol, @kayitTarihi);
                    SELECT last_insert_rowid();
                ";

                using (var insertCmd = new SQLiteCommand(insertQuery, connection))
                {
                    insertCmd.Parameters.AddWithValue("@adSoyad", temizAd);
                    insertCmd.Parameters.AddWithValue("@eposta", guvenliEposta);
                    insertCmd.Parameters.AddWithValue("@sifreHash", "varsayilan_hash");
                    insertCmd.Parameters.AddWithValue("@rol", "Kullanici");
                    insertCmd.Parameters.AddWithValue("@kayitTarihi", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    return Convert.ToInt32(insertCmd.ExecuteScalar());
                }
            }
        }

        public static long AnalizOturumuKaydet(
            string adSoyad,
            DateTime baslangic,
            DateTime bitis,
            int dogruDurusSuresi,
            int bozukDurusSuresi)
        {
            int kullaniciId = KullaniciIdGetirVeyaOlustur(adSoyad);

            using (var connection = GetConnection())
            {
                connection.Open();

                const string query = @"
                    INSERT INTO DURUS_ANALIZI
                        (kullanici_id, oturum_baslangic, oturum_bitis, dogru_durus_suresi, bozuk_durus_suresi)
                    VALUES
                        (@kullaniciId, @baslangic, @bitis, @dogruSure, @bozukSure);
                    SELECT last_insert_rowid();
                ";

                using (var cmd = new SQLiteCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@kullaniciId", kullaniciId);
                    cmd.Parameters.AddWithValue("@baslangic", baslangic.ToString("yyyy-MM-dd HH:mm:ss"));
                    cmd.Parameters.AddWithValue("@bitis", bitis.ToString("yyyy-MM-dd HH:mm:ss"));
                    cmd.Parameters.AddWithValue("@dogruSure", dogruDurusSuresi);
                    cmd.Parameters.AddWithValue("@bozukSure", bozukDurusSuresi);
                    return Convert.ToInt64(cmd.ExecuteScalar());
                }
            }
        }

        public static void UyariKaydiEkle(long analizId, DateTime zaman, string uyariTipi)
        {
            if (analizId <= 0)
                return;

            InitializeDatabase();

            using (var connection = GetConnection())
            {
                connection.Open();

                const string query = @"
                    INSERT INTO UYARI_KAYITLARI (analiz_id, uyari_zamani, uyari_tipi)
                    VALUES (@analizId, @uyariZamani, @uyariTipi);
                ";

                using (var cmd = new SQLiteCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@analizId", analizId);
                    cmd.Parameters.AddWithValue("@uyariZamani", zaman.ToString("yyyy-MM-dd HH:mm:ss"));
                    cmd.Parameters.AddWithValue("@uyariTipi", uyariTipi);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static DataTable GecmisAnalizleriGetir()
        {
            InitializeDatabase();

            using (var connection = GetConnection())
            {
                connection.Open();

                const string query = @"
                    SELECT
                        k.ad_soyad AS [Ad Soyad],
                        d.oturum_bitis AS [Tarih/Saat],
                        d.dogru_durus_suresi AS [Doğru Sn],
                        d.bozuk_durus_suresi AS [Bozuk Sn]
                    FROM DURUS_ANALIZI d
                    INNER JOIN KULLANICILAR k ON k.kullanici_id = d.kullanici_id
                    ORDER BY d.analiz_id DESC;
                ";

                using (var adapter = new SQLiteDataAdapter(query, connection))
                {
                    DataTable dt = new DataTable();
                    adapter.Fill(dt);
                    return dt;
                }
            }
        }

        public static void AnalizKayitlariniTemizle()
        {
            InitializeDatabase();

            using (var connection = GetConnection())
            {
                connection.Open();

                using (var tx = connection.BeginTransaction())
                {
                    using (var cmdUyari = new SQLiteCommand("DELETE FROM UYARI_KAYITLARI;", connection, tx))
                    {
                        cmdUyari.ExecuteNonQuery();
                    }

                    using (var cmdAnaliz = new SQLiteCommand("DELETE FROM DURUS_ANALIZI;", connection, tx))
                    {
                        cmdAnaliz.ExecuteNonQuery();
                    }

                    tx.Commit();
                }
            }
        }
    }
}