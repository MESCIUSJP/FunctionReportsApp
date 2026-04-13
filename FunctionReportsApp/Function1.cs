using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using GrapeCity.ActiveReports;
using GrapeCity.ActiveReports.Export.Pdf.Page;
using GrapeCity.ActiveReports.Rendering.IO;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Attributes;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Enums;
using Microsoft.OpenApi.Models;
using System.Net;
using System.Reflection;
using System.Text.Json;

namespace FunctionReportsApp;

public class Function1
{
    private readonly ILogger<Function1> _logger;

    public Function1(ILogger<Function1> logger)
    {
        _logger = logger;
    }

    [Function("Function1")]
    [OpenApiOperation(operationId: "Run", tags: new[] { "datajson" }, Summary = "Run function", Description = "This function processes a request and returns a PDF.", Visibility = OpenApiVisibilityType.Important)]
    [OpenApiSecurity("function_key", SecuritySchemeType.ApiKey, Name = "code", In = OpenApiSecurityLocationType.Query)]
    [OpenApiParameter(name: "datajson", In = ParameterLocation.Query, Required = true, Type = typeof(string), Description = "The **DataJson** parameter")]
    [OpenApiResponseWithBody(statusCode: HttpStatusCode.OK, contentType: "application/pdf", bodyType: typeof(byte[]), Description = "The OK response")]
    public async Task<IActionResult> Run([HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequest req)
    {
        _logger.LogInformation("C# HTTP trigger function processed a request.");
        //return new OkObjectResult("Welcome to Azure Functions!");

        //クエリパラメータを取得
        string? datajson = req.Query["datajson"];

        //リクエストボディを取得
        string requestBody = await new StreamReader(req.Body).ReadToEndAsync();
        if (!string.IsNullOrWhiteSpace(requestBody) && datajson == null)
        {
            using var doc = JsonDocument.Parse(requestBody);
            var data = doc.RootElement;
            if (data.TryGetProperty("datajson", out var datajsonElement))
            {
                datajson = datajsonElement.GetRawText();
            }
        }

        //ActionResultを設定
        ActionResult result;
        try
        {
            //アセンブリ取得
            var assembly = Assembly.GetExecutingAssembly();

            //レポートファイルのストリームを取得
            using var stream = assembly.GetManifestResourceStream("FunctionReportsApp.Invoice_bluegray.rdlx")
                ?? throw new InvalidOperationException("レポートファイルが見つかりません。");

            //レポートファイルを読み込み
            var pageReport = new PageReport(new StreamReader(stream!));

            //フォントの設定
            pageReport.FontResolver = new EmbeddedFontResolver();


            //レポートにパラメータを設定
            pageReport.Document.Parameters[0].Values[0].Value = datajson;

            //PDF出力設定
            Settings pdfSetting = new Settings();
            PdfRenderingExtension pdfRenderingExtension = new PdfRenderingExtension();
            MemoryStreamProvider outputProvider = new MemoryStreamProvider();

            //PDFレンダリング
            pageReport.Document.Render(pdfRenderingExtension, outputProvider, pdfSetting);

            //PDFファイルをMemoryStreamに変換
            System.IO.MemoryStream ms = new System.IO.MemoryStream();
            outputProvider.GetPrimaryStream().OpenStream().CopyTo(ms);

            //ActionResultにPDFファイルを設定
            result = new FileContentResult(ms.ToArray(), "application/pdf")
            {
                FileDownloadName = "report.pdf"
            };
        }
        catch (Exception ex)    //エラー処理
        {
            //エラー時はステータスコード500を返す
            result = new StatusCodeResult(500);

            //エラーログを出力
            _logger.LogInformation(ex.Message);
        }

        return result;
    }
}