using System;
using System.Configuration;

namespace ComBuy.Catalog
{
    public static class DatabaseConfig
    {
        public const string DefaultConnectionString =
            @"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=ComBuyDB;Integrated Security=True;TrustServerCertificate=True;";

        public static string GetConnectionString()
        {
            var envConnection = Environment.GetEnvironmentVariable("COMBUY_CONNECTION_STRING");
            if (!string.IsNullOrWhiteSpace(envConnection))
            {
                return envConnection.Trim();
            }

            var configSetting = ConfigurationManager.ConnectionStrings["ComBuyDB"];
            if (configSetting != null && !string.IsNullOrWhiteSpace(configSetting.ConnectionString))
            {
                return configSetting.ConnectionString.Trim();
            }

            return DefaultConnectionString;
        }
    }
}
