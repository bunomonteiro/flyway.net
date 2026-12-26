#nullable disable
namespace Flyway.net.Tests
{
    public class FlywayConfigurationTest
    {
        private const string TheUser = "the_user";
        private const string ThePassword = "the_password";

        private string _configurationContent;
        private readonly FlywayConfiguration _configuration;

        public FlywayConfigurationTest()
        {
            _configuration = new FlywayConfiguration(Saver, Loader, configurationFilePath: "flyway.conf");
        }

        [Fact]
        public void SaveConfigurationTest()
        {
            _configuration.User.Value = TheUser;
            _configuration.Password.Value = ThePassword;
            _configuration.Save();

            Assert.NotNull(_configurationContent);
        }

        [Fact]
        public void LoadConfigurationTest()
        {
            SaveConfigurationTest();

            var configuration = _configuration.Load();

            Assert.Equal(TheUser, configuration.User.Value);
            Assert.Equal(ThePassword, configuration.Password.Value);
        }

        private void Saver(string path, string configuration)
        {
            _configurationContent = configuration;
        }

        private string[] Loader(string path)
        {
            return _configurationContent.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
        }
    }
}
