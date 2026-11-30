using Microsoft.AspNetCore.Mvc.Filters;

namespace FoodDelivery.API.Filters
{
    public class ActionLoggingFilter : IAsyncActionFilter
    {
        private readonly ILogger<ActionLoggingFilter> _logger;
        public ActionLoggingFilter(ILogger<ActionLoggingFilter> logger)
        {
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            string controllerName = context.RouteData.Values["controller"]?.ToString() ?? "";

            string actionName = context.RouteData.Values["action"]?.ToString() ?? "";

            // Runs before the controller action
            _logger.LogInformation("Starting action {Controller}.{Action}", controllerName, actionName);

            // Execute the controller action
            ActionExecutedContext executedContext = await next();

            //Runs after the controller action
            if(executedContext.Exception == null || executedContext.ExceptionHandled)
            {
                _logger.LogInformation("Completed action {Controller}.{Action}", controllerName, actionName);
            }
            else
            {
                _logger.LogInformation(executedContext.Exception, "Action {Controller}.{Action} failed", controllerName, actionName);
            }
        }
    }
}
