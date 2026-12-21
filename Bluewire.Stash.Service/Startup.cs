using System;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.AzureAD.UI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Bluewire.Stash.Remote;
using Bluewire.Stash.Service.Controllers;
using Azure.Identity;
using Azure.Storage;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;

namespace Bluewire.Stash.Service
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            var storageRoot = Configuration.GetValue<string>("Service:StashRoot");
            var storageService = new RemoteStashRepositoryService(storageRoot ?? throw new Exception("Service:StashRoot is null."));

            var azureService = CreateAzureStashService();

            services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
                .AddMicrosoftIdentityWebApi(jwt => { }, options => Configuration.Bind("AzureAd", options));

            services.AddControllers();
            services.AddSingleton(storageService);
            services.AddSingleton(azureService);
        }

        private AzureBlobsStashService CreateAzureStashService()
        {
            return new AzureBlobsStashService(
                Configuration.GetConnectionString("AzureBlobs") ?? throw new Exception("AzureBlobs is null."),
                Configuration.GetValue<string>("Service:AzureBlobsContainer") ?? throw new Exception("Service:AzureBlobsContainer is null."));
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseHttpsRedirection();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
            });
        }
    }
}
