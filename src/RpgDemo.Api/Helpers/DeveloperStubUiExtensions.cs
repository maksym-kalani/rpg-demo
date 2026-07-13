namespace RpgDemo.Api.Helpers;

public static class DeveloperStubUiExtensions
{
    extension(WebApplication app)
    {
        public WebApplication UseDeveloperStubUi()
        {
            if (app.Environment.IsDevelopment())
            {
                app.UseStaticFiles();
            }

            return app;
        }
    }
}
