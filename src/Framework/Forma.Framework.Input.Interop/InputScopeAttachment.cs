namespace Forma.Framework.Input.Interop;

using Forma.Framework.JavaScript.Interop;

/// <summary>The key and generation the browser holds a scope's registration under, among the router's attachments.</summary>
/// <param name="Attachments">The router's attachments.</param>
/// <param name="Key">The key the registration is held under.</param>
/// <param name="Generation">The registration's generation.</param>
internal sealed record InputScopeAttachment(JSAttachments Attachments, Guid Key, int Generation);
