using Microsoft.Extensions.Logging;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace LinkedInUtils.Core.Services;

public class LinkedInContentService
{
    private const string ContentClassName = "break-words";
    private static readonly TimeSpan ContentWaitTimeout = TimeSpan.FromSeconds(10);

    private readonly ILogger<LinkedInContentService> _logger;

    public LinkedInContentService(ILogger<LinkedInContentService> logger)
    {
        _logger = logger;
    }

    public Task<string> GetContentAsync(string url) =>
        Task.Run(() => GetContent(url));

    private string GetContent(string url)
    {
        ChromeDriver? driver = null;

        try
        {
            driver = CreateDriver();

            _logger.LogInformation("Navigating to LinkedIn post: {Url}", url);
            driver.Navigate().GoToUrl(url);

            var wait = new WebDriverWait(driver, ContentWaitTimeout);
            var content = wait.Until(d => d.FindElement(By.ClassName(ContentClassName))).Text;

            _logger.LogInformation("Content found, length: {Length} characters", content.Length);
            return content;
        }
        catch (Exception ex) when (ex is WebDriverTimeoutException or NoSuchElementException)
        {
            var message = $"Content not found on page: {ex.Message}";
            _logger.LogError(ex, "{Message}", message);
            throw new LinkedInUtilsException(message, ex);
        }
        catch (WebDriverException ex)
        {
            var message = $"WebDriver error: {ex.Message}";
            _logger.LogError(ex, "{Message}", message);
            throw new LinkedInUtilsException(message, ex);
        }
        finally
        {
            QuitDriver(driver);
        }
    }

    private static ChromeDriver CreateDriver()
    {
        var chromeBinaryPath = Environment.GetEnvironmentVariable("CHROME_DRIVER_PATH");

        var options = new ChromeOptions();
        if (!string.IsNullOrEmpty(chromeBinaryPath))
        {
            options.BinaryLocation = chromeBinaryPath;

            // Necessary options for a server environment
            options.AddArguments(
                "--headless",
                "--no-sandbox",
                "--disable-dev-shm-usage",
                "--disable-gpu",
                "--user-data-dir=/tmp/chrome-user-data",
                "--remote-debugging-port=9222",
                "--disable-extensions",
                "--disable-plugins",
                "--window-size=1920,1080",
                "--disable-web-security",
                "--allow-running-insecure-content");
        }

        return new ChromeDriver(options);
    }

    private void QuitDriver(ChromeDriver? driver)
    {
        if (driver is null)
            return;

        try
        {
            driver.Quit();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to quit the Chrome driver");
        }
    }
}
