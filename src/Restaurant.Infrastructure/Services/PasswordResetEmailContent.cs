using System.Net;

namespace Restaurant.Infrastructure.Services;

internal static class PasswordResetEmailContent
{
    public static string BuildPlainText(string? displayName, string resetUrl, int validMinutes)
    {
        var greeting = string.IsNullOrWhiteSpace(displayName) ? "Hola," : $"Hola {displayName.Trim()},";
        return
            $"{greeting}\n\n" +
            "Recibimos una solicitud para restablecer la contraseña de su cuenta en Host.\n\n" +
            $"Abra este enlace (válido {validMinutes} minutos):\n{resetUrl}\n\n" +
            "Si usted no solicitó este cambio, ignore este correo.\n\n" +
            "— Equipo Host / Hinova\n";
    }

    public static string BuildHtml(string? displayName, string resetUrl, int validMinutes)
    {
        var safeName = string.IsNullOrWhiteSpace(displayName)
            ? null
            : WebUtility.HtmlEncode(displayName.Trim());
        var greeting = safeName is null ? "Hola," : $"Hola {safeName},";
        var safeUrl = WebUtility.HtmlEncode(resetUrl);

        return $$"""
            <!DOCTYPE html>
            <html lang="es">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>Restablecer contraseña</title>
            </head>
            <body style="margin:0;padding:0;background:#f4f4f5;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:#18181b;">
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background:#f4f4f5;padding:24px 12px;">
                <tr>
                  <td align="center">
                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:520px;background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e4e4e7;">
                      <tr>
                        <td style="background:#111827;padding:20px 24px;text-align:center;">
                          <div style="font-size:22px;font-weight:700;letter-spacing:0.02em;color:#ffffff;">Host</div>
                          <div style="font-size:12px;color:#a1a1aa;margin-top:4px;">by Hinova</div>
                        </td>
                      </tr>
                      <tr>
                        <td style="padding:28px 24px 8px 24px;">
                          <p style="margin:0 0 16px 0;font-size:16px;line-height:1.5;">{{greeting}}</p>
                          <p style="margin:0 0 16px 0;font-size:15px;line-height:1.55;color:#3f3f46;">
                            Recibimos una solicitud para restablecer la contraseña de su cuenta en Host.
                          </p>
                          <p style="margin:0 0 24px 0;font-size:15px;line-height:1.55;color:#3f3f46;">
                            El enlace es válido durante <strong>{{validMinutes}} minutos</strong>.
                          </p>
                          <table role="presentation" cellspacing="0" cellpadding="0" style="margin:0 auto 24px auto;">
                            <tr>
                              <td align="center" style="border-radius:8px;background:#2563eb;">
                                <a href="{{safeUrl}}"
                                   style="display:inline-block;padding:12px 22px;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:8px;">
                                  Restablecer contraseña
                                </a>
                              </td>
                            </tr>
                          </table>
                          <p style="margin:0 0 8px 0;font-size:12px;line-height:1.5;color:#71717a;">
                            Si el botón no funciona, copie y pegue este enlace en su navegador:
                          </p>
                          <p style="margin:0 0 20px 0;font-size:12px;line-height:1.5;word-break:break-all;">
                            <a href="{{safeUrl}}" style="color:#2563eb;">{{safeUrl}}</a>
                          </p>
                          <p style="margin:0;font-size:13px;line-height:1.5;color:#71717a;">
                            Si usted no solicitó este cambio, ignore este correo.
                          </p>
                        </td>
                      </tr>
                      <tr>
                        <td style="padding:16px 24px 22px 24px;border-top:1px solid #f4f4f5;">
                          <p style="margin:0;font-size:12px;line-height:1.5;color:#a1a1aa;text-align:center;">
                            Host · Hinova · <a href="mailto:contactenos@hinova.co" style="color:#71717a;text-decoration:none;">contactenos@hinova.co</a>
                          </p>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }
}
