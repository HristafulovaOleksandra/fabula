using System.Net;
using System.Text;

namespace Fabula.Tests.Integration;

public class FakeTtsHandler : HttpMessageHandler
{
    private static int calls;

    public static int Calls => calls;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes("ID3" + body))
        };
    }
}
