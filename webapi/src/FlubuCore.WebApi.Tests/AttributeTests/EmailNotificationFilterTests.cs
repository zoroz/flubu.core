using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using FlubuCore.WebApi.Configuration;
using FlubuCore.WebApi.Controllers;
using FlubuCore.WebApi.Controllers.Attributes;
using FlubuCore.WebApi.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace FlubuCore.WebApi.Tests.AttributeTests
{
    public class EmailNotificationFilterTests
    {
        private readonly INotificationService _notificationService;
        private readonly IOptions<WebApiSettings> _webApiOptions;
        private readonly WebApiSettings _webApiSettings;
        private readonly ActionExecutingContext _context;
        private EmailNotificationFilterImpl _filter;

        public EmailNotificationFilterTests()
        {
            _webApiSettings = new WebApiSettings();
            _webApiOptions = Substitute.For<IOptions<WebApiSettings>>();

            _webApiOptions.Value.Returns(_webApiSettings);
            _notificationService = Substitute.For<INotificationService>();
            var httpContext = Substitute.For<HttpContext>();
            var request = Substitute.For<HttpRequest>();
            request.Host.Returns(new HostString("localhost", 2000));
            request.Path.Returns(new PathString("/test"));
            request.PathBase.Returns(new PathString("/localhost"));
            request.QueryString.Returns(new QueryString("?test=3"));
            request.Scheme.Returns("https");
            httpContext.Request.Returns(request);
            _context = new ActionExecutingContext(new ActionContext(httpContext, Substitute.For<RouteData>(), Substitute.For<ActionDescriptor>()), new List<IFilterMetadata>(), new ConcurrentDictionary<string, object>(), Substitute.For<Controller>());
        }

        [Fact]
        public async Task EmailNotificationDisabled()
        {
            _webApiSettings.SecurityNotificationsEnabled = false;
            _filter = new EmailNotificationFilterImpl(new NotificationFilter[0], _notificationService, _webApiOptions);
            await _filter.OnActionExecutionAsync(_context, Target);

            await _notificationService.DidNotReceive().SendEmailAsync(Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public async Task EmailNotificationEnabledFilteredOut()
        {
            _webApiSettings.SecurityNotificationsEnabled = true;
            _webApiSettings.NotificationFilters = new List<NotificationFilter>() { NotificationFilter.ExecuteScript };
            _filter = new EmailNotificationFilterImpl(new[] { NotificationFilter.FailedGetToken }, _notificationService, _webApiOptions);
            await _filter.OnActionExecutionAsync(_context, Target);

            await _notificationService.DidNotReceive().SendEmailAsync(Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public async Task EmailNotificationEnabledNoFilters()
        {
            _webApiSettings.SecurityNotificationsEnabled = true;
            _webApiSettings.NotificationFilters = null;
            _filter = new EmailNotificationFilterImpl(new[] { NotificationFilter.ExecuteScript }, _notificationService, _webApiOptions);

            await _filter.OnActionExecutionAsync(_context, Target);

            await _notificationService.Received(1).SendEmailAsync(Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public async Task EmailNotificationEnabledNoFilters2()
        {
            _webApiSettings.SecurityNotificationsEnabled = true;
            _webApiSettings.NotificationFilters = new List<NotificationFilter>();
            _filter = new EmailNotificationFilterImpl(new[] { NotificationFilter.ExecuteScript }, _notificationService, _webApiOptions);

            await _filter.OnActionExecutionAsync(_context, Target);

            await _notificationService.Received(1).SendEmailAsync(Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public async Task EmailNotificationEnabledFiltersMatches()
        {
            _webApiSettings.SecurityNotificationsEnabled = true;
            _webApiSettings.NotificationFilters = new List<NotificationFilter>() { NotificationFilter.ExecuteScript, NotificationFilter.GetToken };
            _filter = new EmailNotificationFilterImpl(new[] { NotificationFilter.ExecuteScript }, _notificationService, _webApiOptions);

            await _filter.OnActionExecutionAsync(_context, Target);

            await _notificationService.Received(1).SendEmailAsync(Arg.Any<string>(), Arg.Any<string>());
        }

        private Task<ActionExecutedContext> Target()
        {
            return Task.FromResult(new ActionExecutedContext(
                new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()),
                new List<IFilterMetadata>(), new PackagesController(null, null)));
        }
    }
}
