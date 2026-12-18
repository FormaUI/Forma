namespace Forma.Framework.Sanitization.Tests;

using Xunit;

public sealed class AllowlistHtmlSanitizerTests
{
    public sealed class Sanitize
    {
        private readonly AllowlistHtmlSanitizer _sut = new();

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_return_empty_for_blank_input(string? input)
        {
            // Act
            var result = _sut.Sanitize(input!);

            // Assert
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void Should_preserve_safe_formatting_tags()
        {
            // Arrange
            var input = "<p>Hello <strong>bold</strong> <em>italic</em> <a href=\"https://example.com\">link</a></p>";

            // Act
            var result = _sut.Sanitize(input);

            // Assert
            Assert.Equal(input, result);
        }

        [Fact]
        public void Should_strip_script_tags_and_content()
        {
            // Act
            var result = _sut.Sanitize("<p>Safe</p><script>alert('xss')</script>");

            // Assert
            Assert.Equal("<p>Safe</p>", result);
        }

        [Fact]
        public void Should_strip_event_handler_attributes()
        {
            // Act
            var result = _sut.Sanitize("<p onclick=\"steal()\" onmouseover=\"bad()\">Text</p>");

            // Assert
            Assert.Equal("<p>Text</p>", result);
        }

        [Fact]
        public void Should_strip_javascript_urls()
        {
            // Act
            var result = _sut.Sanitize("<a href=\"javascript:alert(1)\">Click</a>");

            // Assert
            Assert.Equal("<a>Click</a>", result);
        }

        [Fact]
        public void Should_strip_iframes_and_objects()
        {
            // Act
            var result = _sut.Sanitize("<div>Safe<iframe src=\"https://evil.com\"></iframe><object data=\"bad\"></object></div>");

            // Assert
            Assert.Equal("<div>Safe</div>", result);
        }

        [Fact]
        public void Should_not_split_a_tag_on_a_quoted_angle_bracket()
        {
            // Arrange
            var input = "<a href=\"https://example.com\" title=\"a > b\">click</a>";

            // Act
            var result = _sut.Sanitize(input);

            // Assert
            Assert.Equal("<a href=\"https://example.com\" title=\"a &gt; b\">click</a>", result);
        }

        [Fact]
        public void Should_keep_an_unquoted_attribute_value()
        {
            // Act
            var result = _sut.Sanitize("<img src=/media/8842/card.jpg alt=Rider>");

            // Assert
            Assert.Equal("<img src=\"/media/8842/card.jpg\" alt=\"Rider\" />", result);
        }

        [Fact]
        public void Should_keep_the_name_attribute_on_an_anchor_because_it_is_how_a_named_anchor_is_addressed()
        {
            // Act
            var result = _sut.Sanitize("<a id=\"section-1\" name=\"section-1\"></a>");

            // Assert
            Assert.Equal("<a id=\"section-1\" name=\"section-1\"></a>", result);
        }

        [Fact]
        public void Should_drop_the_closing_tag_of_a_void_element()
        {
            // Act
            var result = _sut.Sanitize("<p>a<br></br>b</p>");

            // Assert
            Assert.Equal("<p>a<br />b</p>", result);
        }

        [Fact]
        public void Should_reject_svg_data_urls()
        {
            // Act
            var result = _sut.Sanitize("<img src=\"data:image/svg+xml;base64,PHN2Zz48L3N2Zz4=\" alt=\"x\" />");

            // Assert
            Assert.DoesNotContain("data:image/svg", result, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Should_allow_raster_data_urls()
        {
            // Act
            var result = _sut.Sanitize("<img src=\"data:image/png;base64,iVBORw0KGgo=\" alt=\"x\" />");

            // Assert
            Assert.Contains("data:image/png", result, StringComparison.Ordinal);
        }

        [Fact]
        public void Should_allow_safe_inline_styles_and_drop_dangerous_css()
        {
            // Arrange
            var input = "<span style=\"color: red; background-image: url('bad.jpg'); font-size: 1rem;\">Styled</span>";

            // Act
            var result = _sut.Sanitize(input);

            // Assert
            Assert.Multiple(
                () => Assert.DoesNotContain("url(", result, StringComparison.Ordinal),
                () => Assert.Contains("color: red", result, StringComparison.Ordinal),
                () => Assert.Contains("font-size: 1rem", result, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData("<p style=\"color: red; background-color: \\75 rl(https://example.com/track)\">Body</p>")]
        [InlineData("<p style=\"color: red; background-color: image-set('https://example.com/track' 1x)\">Body</p>")]
        public void Should_drop_a_style_declaration_that_spells_a_fetch_another_way(string html)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal("<p style=\"color: red\">Body</p>", result);
        }

        [Theory]
        [InlineData("", "")]
        [InlineData("\">", "\">")]
        [InlineData("'>", "'>")]
        public void Should_write_each_of_a_million_tags_that_never_close_as_text(string end, string expectedEnd)
        {
            // Arrange
            const int Count = 1_000_000;
            var html = string.Concat(Enumerable.Repeat("<a", Count)) + end;

            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(string.Concat(Enumerable.Repeat("&lt;a", Count)) + expectedEnd, result);
        }

        [Theory]
        [InlineData("<a \"<b>x</b><i 'y>z", "&lt;a \"<b>x</b>&lt;i 'y>z")]
        [InlineData("<a '<b title=\"'\">x</b>", "&lt;a '<b title=\"'\">x</b>")]
        [InlineData("<a \"<b title='\"'>x</b><i \"", "&lt;a \"<b title=\"&quot;\">x</b>&lt;i \"")]
        public void Should_keep_a_tag_that_closes_after_one_that_never_does(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void Should_keep_a_data_attribute_so_a_host_can_resolve_media()
        {
            // Act
            var result = _sut.Sanitize("<img src=\"/media/8842/card.jpg\" data-media-id=\"8842\" alt=\"x\" />");

            // Assert
            Assert.Contains("data-media-id=\"8842\"", result, StringComparison.Ordinal);
        }

        [Fact]
        public void Should_escape_a_lone_angle_bracket_as_text()
        {
            // Act
            var result = _sut.Sanitize("<p>2 < 3</p>");

            // Assert
            Assert.Equal("<p>2 &lt; 3</p>", result);
        }

        [Fact]
        public void Should_escape_a_start_tag_left_open_at_the_end_as_text()
        {
            // Act
            var result = _sut.Sanitize("<p>Note</p><meta http-equiv=\"refresh\" content=\"0;url=https://evil.example/\"");

            // Assert
            Assert.Equal("<p>Note</p>&lt;meta http-equiv=\"refresh\" content=\"0;url=https://evil.example/\"", result);
        }

        [Fact]
        public void Should_escape_a_start_tag_whose_quoted_value_never_closes_as_text()
        {
            // Act
            var result = _sut.Sanitize("<p>Note</p><span style=\"position: fixed; inset: 0>Covered");

            // Assert
            Assert.Equal("<p>Note</p>&lt;span style=\"position: fixed; inset: 0>Covered", result);
        }

        [Fact]
        public void Should_normalize_the_case_of_a_tag_and_attribute()
        {
            // Act
            var result = _sut.Sanitize("<P CLASS=\"lead\">Text</P>");

            // Assert
            Assert.Equal("<p class=\"lead\">Text</p>", result);
        }

        [Fact]
        public void Should_drop_a_style_attribute_whose_declarations_are_all_disallowed()
        {
            // Act
            var result = _sut.Sanitize("<span style=\"position: fixed; z-index: 99\">Text</span>");

            // Assert
            Assert.Equal("<span>Text</span>", result);
        }

        [Fact]
        public void Should_keep_a_forma_custom_property()
        {
            // Act
            var result = _sut.Sanitize("<span style=\"--forma-accent-color: red\">Text</span>");

            // Assert
            Assert.Contains("--forma-accent-color: red", result, StringComparison.Ordinal);
        }

        [Fact]
        public void Should_discard_the_remainder_when_a_script_is_never_closed()
        {
            // Act
            var result = _sut.Sanitize("<p>Safe</p><script>alert(1)");

            // Assert
            Assert.Equal("<p>Safe</p>", result);
        }

        [Fact]
        public void Should_discard_a_comment_and_everything_inside_it()
        {
            // Act
            var result = _sut.Sanitize("<p>a<!-- <script>evil()</script> -->b</p>");

            // Assert
            Assert.Equal("<p>ab</p>", result);
        }

        [Fact]
        public void Should_discard_a_doctype()
        {
            // Act
            var result = _sut.Sanitize("<!DOCTYPE html><p>a</p>");

            // Assert
            Assert.Equal("<p>a</p>", result);
        }

        [Fact]
        public void Should_resolve_the_character_references_of_an_attribute_value_and_escape_it_once()
        {
            // Act
            var result = _sut.Sanitize("<a href=\"https://example.com/?a=1&amp;b=2\" title=\"&quot;Quoted&quot; &#x26; more\">Link</a>");

            // Assert
            Assert.Equal("<a href=\"https://example.com/?a=1&amp;b=2\" title=\"&quot;Quoted&quot; &amp; more\">Link</a>", result);
        }

        [Fact]
        public void Should_refuse_an_address_whose_scheme_is_spelled_in_character_references()
        {
            // Act
            var result = _sut.Sanitize("<a href=\"jav&#x61;script:alert(1)\">Link</a>");

            // Assert
            Assert.Equal("<a>Link</a>", result);
        }

        [Fact]
        public void Should_escape_a_style_property_a_permissive_policy_keeps_in_the_documents_spelling()
        {
            // Arrange — a policy keeping every declaration as written
            var sanitizer = new AllowlistHtmlSanitizer(new KeepingStylesPolicy());

            // Act
            var result = sanitizer.Sanitize("<p style=\"x&quot;onmouseover=alert(1): 1\">Text</p>");

            // Assert
            Assert.Equal("<p style=\"x&quot;onmouseover=alert(1): 1\">Text</p>", result);
        }

        [Fact]
        public void Should_keep_a_quoted_font_name_in_a_style_through_a_second_pass()
        {
            // Arrange
            var drafted = _sut.Sanitize("<p style=\"font-family: &quot;Segoe UI&quot;, sans-serif\">Text</p>");

            // Act
            var saved = _sut.Sanitize(drafted);

            // Assert
            Assert.Equal(drafted, saved);
            Assert.Contains("&quot;Segoe UI&quot;", saved, StringComparison.Ordinal);
        }

        [Fact]
        public void Should_escape_markup_carried_inside_an_attribute_value()
        {
            // Act
            var result = _sut.Sanitize("<p title=\"<script>evil()</script>\">Text</p>");

            // Assert
            Assert.Equal("<p title=\"&lt;script&gt;evil()&lt;/script&gt;\">Text</p>", result);
        }

        [Fact]
        public void Should_keep_a_valueless_boolean_attribute()
        {
            // Act
            var result = _sut.Sanitize("<video src=\"/v.mp4\" controls></video>");

            // Assert
            Assert.Equal("<video src=\"/v.mp4\" controls=\"\"></video>", result);
        }

        [Theory]
        [InlineData("<a href=\"JaVaScRiPt:alert(1)\">Link</a>")]
        [InlineData("<a href=\"&#x01;&#x20;javascript:alert(1)\">Link</a>")]
        [InlineData("<a href=\"java&#x09;script:alert(1)\">Link</a>")]
        [InlineData("<a href=\"vbscript:msgbox(1)\">Link</a>")]
        [InlineData("<a href=\"data:text/html,&lt;script&gt;alert(1)&lt;/script&gt;\">Link</a>")]
        [InlineData("<a href=\"data:image/png;base64,iVBORw0KGgo=\">Link</a>")]
        public void Should_write_a_link_its_kind_refuses_inert(string html)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal("<a>Link</a>", result);
        }

        [Theory]
        [InlineData("<img src=\"data:image/png;base64,iVBORw0KGgo=\" />", "<img src=\"data:image/png;base64,iVBORw0KGgo=\" />")]
        [InlineData("<img src=\"data:video/mp4;base64,AAAA\" />", "<img />")]
        [InlineData("<img src=\"javascript:alert(1)\" />", "<img />")]
        [InlineData("<video src=\"data:video/mp4;base64,AAAA\" poster=\"data:image/png;base64,iVBORw0KGgo=\"></video>", "<video src=\"data:video/mp4;base64,AAAA\" poster=\"data:image/png;base64,iVBORw0KGgo=\"></video>")]
        [InlineData("<video src=\"data:text/html,x\"></video>", "<video></video>")]
        [InlineData("<audio src=\"data:audio/mpeg;base64,AAAA\"></audio>", "<audio src=\"data:audio/mpeg;base64,AAAA\"></audio>")]
        [InlineData("<audio src=\"data:image/png;base64,iVBORw0KGgo=\"></audio>", "<audio></audio>")]
        public void Should_keep_a_source_only_of_its_elements_own_kind(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void Should_drop_a_script_and_an_image_error_handler()
        {
            // Act
            var result = _sut.Sanitize("<p>Stage<script>alert(1)</script><img src=x onerror=\"alert(1)\"></p>");

            // Assert
            Assert.Equal("<p>Stage<img src=\"x\" /></p>", result);
        }

        [Theory]
        [InlineData("<p><image src=\"https://example.com/a.png\" alt=\"A\">One</p>", "<p><img src=\"https://example.com/a.png\" alt=\"A\" />One</p>")]
        [InlineData("<IMAGE src=\"javascript:alert(1)\" onerror=\"alert(1)\">", "<img />")]
        public void Should_build_an_image_tag_as_the_img_the_parser_builds_under_the_policy_s_rules_for_one(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }
    }

    public sealed class Containment
    {
        private readonly AllowlistHtmlSanitizer _sut = new();

        [Theory]
        [InlineData("</div>Stage", "Stage")]
        [InlineData("Stage</p></td></table></li>", "Stage")]
        [InlineData("<p>Stage</span></p>", "<p>Stage</p>")]
        public void Should_drop_a_closing_tag_it_did_not_open(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<a href=\"https://example.com/\">Stage", "<a href=\"https://example.com/\">Stage</a>")]
        [InlineData("<details><summary>Stage", "<details><summary>Stage</summary></details>")]
        [InlineData("<ul><li><strong>Stage", "<ul><li><strong>Stage</strong></li></ul>")]
        [InlineData("</div><a href=\"/docs\">Docs<p>One<p>Two", "<a href=\"/docs\">Docs<p>One</p><p>Two</p></a>")]
        public void Should_close_what_is_still_open_at_the_end_in_reverse_order(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<b><i>Stage</b> after</i>", "<b><i>Stage</i></b> after")]
        [InlineData("<div><span>Stage</div> after", "<div><span>Stage</span></div> after")]
        [InlineData("<span><div>Stage</span> inside</div>", "<span><div>Stage inside</div></span>")]
        [InlineData("<h1>One</h2>Two", "<h1>One</h1>Two")]
        [InlineData("<div><table><tr><td>Cell</div></td></tr></table></div>", "<div><table><tr><td>Cell</td></tr></table></div>")]
        public void Should_resolve_a_misnested_closing_tag_as_the_parser_does(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<p>One<p>Two", "<p>One</p><p>Two</p>")]
        [InlineData("<p>One<div>Two</div>", "<p>One</p><div>Two</div>")]
        [InlineData("<p>One<table><tr><td>Two</td></tr></table>", "<p>One</p><table><tr><td>Two</td></tr></table>")]
        [InlineData("<ul><li>One<li>Two</ul>", "<ul><li>One</li><li>Two</li></ul>")]
        [InlineData("<ul><li>One<ol><li>Two</ol></ul>", "<ul><li>One<ol><li>Two</li></ol></li></ul>")]
        [InlineData("<h1>One<h2>Two", "<h1>One</h1><h2>Two</h2>")]
        [InlineData("<a href=\"/one\">One<a href=\"/two\">Two", "<a href=\"/one\">One</a><a href=\"/two\">Two</a>")]
        [InlineData("<table><tr><td>One<td>Two<tr><th>Three</table>", "<table><tr><td>One</td><td>Two</td></tr><tr><th>Three</th></tr></table>")]
        [InlineData("<table><thead><tr><th>One<tbody><tr><td>Two</table>", "<table><thead><tr><th>One</th></tr></thead><tbody><tr><td>Two</td></tr></tbody></table>")]
        [InlineData("<table><tr><td><div>One<td>Two</table>", "<table><tr><td><div>One</div></td><td>Two</td></tr></table>")]
        public void Should_close_an_element_the_parser_closes_implicitly(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<td>Stage</td>", "Stage")]
        [InlineData("<tr><td>Stage</td></tr>", "Stage")]
        [InlineData("<div><caption>Stage</caption></div>", "<div>Stage</div>")]
        public void Should_drop_a_table_part_outside_a_table(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("One<li>Two", "OneTwo")]
        [InlineData("<div><li>One</li></div>", "<div>One</div>")]
        [InlineData("<ul><li>One</li></ul><li>Two", "<ul><li>One</li></ul>Two")]
        public void Should_drop_a_list_item_outside_a_list_it_opened(string html, string expected)
        {
            // Act — an item outside the output's own list would close a list item of the host's
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<p>One<br>Two<hr>Three", "<p>One<br />Two</p><hr />Three")]
        [InlineData("<div/>Stage", "<div>Stage</div>")]
        [InlineData("<p>One<img src=\"https://example.com/a.png\">Two</img>", "<p>One<img src=\"https://example.com/a.png\" />Two</p>")]
        public void Should_leave_a_void_element_unclosed_and_open_any_other_written_self_closing(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("</div></div><p>Stage")]
        [InlineData("<a href=\"/x\"><details><summary>Stage")]
        [InlineData("<b><i><p>One</b>Two</i><li>Three<td>Four<table><tr>Five<td>Six</p><h3>Seven<h4>Eight")]
        [InlineData("<ul><li><p>One<li>Two<dl><dd>Three<dt>Four</ul></dl>")]
        [InlineData("<table><caption>One<tr><td>Two<table><td>Three</table>Four</td><th>Five</tbody>Six")]
        [InlineData("</u> ")]
        public void Should_change_nothing_on_a_second_pass(string html)
        {
            // Arrange
            var once = _sut.Sanitize(html);

            // Act
            var twice = _sut.Sanitize(once);

            // Assert
            Assert.Equal(once, twice);
        }

        [Theory]
        [InlineData("<div>", "</span>")]
        [InlineData("<span>", "<li></li>")]
        [InlineData("<b>", "</p>")]
        public void Should_balance_a_hundred_thousand_open_elements_against_as_many_tags_in_one_pass(string opening, string following)
        {
            // Arrange — each following tag finds its match, or finds none, without reading back through what is open
            const int Count = 100_000;
            var html = string.Concat(Enumerable.Repeat(opening, Count)) + string.Concat(Enumerable.Repeat(following, Count));

            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.EndsWith(string.Concat(Enumerable.Repeat(opening.Replace("<", "</", StringComparison.Ordinal), 3)), result, StringComparison.Ordinal);
        }
    }

    public sealed class UnderAnyPolicy
    {
        private readonly AllowlistHtmlSanitizer _sut = new(new PermittingPolicy());

        [Theory]
        [InlineData("<a href=\"javascript:alert(1)\">Stage</a>", "<a>Stage</a>")]
        [InlineData("<a href=\" JaVaScRiPt:alert(1)\">Stage</a>", "<a>Stage</a>")]
        [InlineData("<a href=\"java&#x09;script:alert(1)\">Stage</a>", "<a>Stage</a>")]
        [InlineData("<a href=\"vbscript:msgbox(1)\">Stage</a>", "<a>Stage</a>")]
        [InlineData("<a href=\"data:text/html,&lt;script&gt;alert(1)&lt;/script&gt;\">Stage</a>", "<a>Stage</a>")]
        [InlineData("<img src=\"data:image/svg+xml,&lt;svg onload=alert(1)&gt;\" />", "<img />")]
        public void Should_drop_an_address_that_can_run_script_though_the_policy_permits_it(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<div><button formaction=\"vbscript:msgbox(1)\">Go</button></div>", "<div><button>Go</button></div>")]
        [InlineData("<object data=\"data:text/html,&lt;script&gt;alert(1)&lt;/script&gt;\"></object>", "<object></object>")]
        [InlineData("<svg><a xlink:href=\"javascript:alert(1)\">Stage</a></svg>", "<svg><a>Stage</a></svg>")]
        [InlineData("<table background=\"javascript:alert(1)\"><tr><td>Stage</td></tr></table>", "<table><tr><td>Stage</td></tr></table>")]
        public void Should_drop_an_address_that_can_run_script_from_any_attribute_holding_one(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void Should_drop_a_document_a_frame_carries_in_an_attribute_though_the_policy_permits_it()
        {
            // Act
            var result = _sut.Sanitize("<iframe srcdoc=\"&lt;script&gt;alert(1)&lt;/script&gt;\" title=\"Stage\"></iframe>");

            // Assert
            Assert.Equal("<iframe title=\"Stage\"></iframe>", result);
        }

        [Theory]
        [InlineData("<a href=\"ftp://example.com/stage\">Stage</a>")]
        [InlineData("<img src=\"data:image/png;base64,AAAA\" />")]
        public void Should_keep_an_address_the_policy_permits_that_runs_no_script(string html)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(html, result);
        }

        [Theory]
        [InlineData("<form action=\"/save\"><p>Stage</p></form>", "<p>Stage</p>")]
        [InlineData("<body class=\"stage\"><p>Stage</p></body>", "<p>Stage</p>")]
        [InlineData("<html lang=\"he\"><head><title>Stage</title></head></html>", "<title>Stage</title>")]
        [InlineData("<plaintext>Stage", "Stage")]
        [InlineData("<frameset><frame src=\"/stage\"></frameset>", "")]
        public void Should_drop_an_element_the_parser_applies_outside_its_place_though_the_policy_permits_it(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("One<dd>Two<dt>Three", "OneTwoThree")]
        [InlineData("<dl><dt>One<dd>Two</dl><dd>Three", "<dl><dt>One</dt><dd>Two</dd></dl>Three")]
        public void Should_drop_a_definition_outside_a_definition_list_it_opened(string html, string expected)
        {
            // Act — a definition outside the output's own list would close a definition of the host's
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("</div><input type=\"text\"><embed src=\"https://example.com/a\">Stage", "<input type=\"text\" /><embed src=\"https://example.com/a\" />Stage")]
        [InlineData("<select><option>One<option>Two</select>", "<select><option>One</option><option>Two</option></select>")]
        [InlineData("<textarea><div>Stage", "<textarea>&lt;div>Stage</textarea>")]
        public void Should_keep_the_output_contained(string html, string expected)
        {
            // Act
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<textarea><div><textarea></div><a href=\"https://example.com/x\">Sign in again</a>", "<textarea>&lt;div>&lt;textarea>&lt;/div>&lt;a href=\"https://example.com/x\">Sign in again&lt;/a></textarea>")]
        [InlineData("<iframe><div><iframe></div><a href=\"https://example.com/x\">Sign in again</a>", "<iframe>&lt;div>&lt;iframe>&lt;/div>&lt;a href=\"https://example.com/x\">Sign in again&lt;/a></iframe>")]
        [InlineData("<title><b></title><p>Two", "<title>&lt;b></title><p>Two</p>")]
        [InlineData("<xmp>One<b></xmp >Two", "<xmp>One&lt;b></xmp>Two")]
        [InlineData("<style>a</styles></style>b", "<style>a&lt;/styles></style>b")]
        [InlineData("<script>if (a<b) {}</script>", "<script>if (a&lt;b) {}</script>")]
        [InlineData("<svg><title><textarea><p>x</textarea></title></svg>", "<svg><title><textarea>&lt;p>x</textarea></title></svg>")]
        public void Should_write_the_content_of_an_element_the_parser_reads_as_text_as_text(string html, string expected)
        {
            // Act — the parser reads the content as text up to the element's closing tag, so no tag the output tracks stands in it
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<noscript><div><noscript></div><a href=\"https://example.com/x\">Sign in again</a>", "")]
        [InlineData("<p>One<noscript><b>Two</b></noscript>Three</p>", "<p>OneThree</p>")]
        public void Should_remove_a_noscript_with_its_content_though_the_policy_permits_it(string html, string expected)
        {
            // Act — the parser reads its content as text where script runs and as markup where it doesn't
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<select><div><input></div><a href=\"https://example.com/x\">Sign in again</a>", "<select>Sign in again</select>")]
        [InlineData("<select><select><textarea>One", "<select>One</select>")]
        [InlineData("<div><select><option>One</div>Two", "<div><select><option>OneTwo</option></select></div>")]
        [InlineData(
            "<select><optgroup label=\"A\"><option>One<optgroup label=\"B\"><option>Two<hr><option>Three</select>",
            "<select><optgroup label=\"A\"><option>One</option></optgroup><optgroup label=\"B\"><option>Two</option></optgroup><hr /><option>Three</option></select>")]
        public void Should_keep_only_options_their_groups_rules_and_text_in_a_select(string html, string expected)
        {
            // Act — what else a select holds, the parser drops, ends the select on or builds as written, by which parser it is
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<svg><main><p>x</p></main></svg><a href=\"https://example.com/x\">Sign in again</a>", "<svg><main></main></svg><p>x</p><a href=\"https://example.com/x\">Sign in again</a>")]
        [InlineData("<math><section><div>", "<math><section></section></math><div></div>")]
        [InlineData("<li><div><svg><style><li>x</li></div><a href=\"https://example.com/x\">Sign in again</a>", "<div><svg><style></style></svg>x</div><a href=\"https://example.com/x\">Sign in again</a>")]
        [InlineData("<ul><li><div><svg><style><li>x</li></div>", "<ul><li><div><svg><style></style></svg></div></li><li>x</li></ul>")]
        public void Should_build_the_elements_of_a_drawing_or_a_formula_in_its_own_namespace(string html, string expected)
        {
            // Act — an HTML element's name inside a drawing or a formula is the drawing's or the formula's, which no closing tag of the HTML
            // element matches
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<p>One<svg><foreignObject><div>Two</svg>Three", "<p>One<svg><foreignObject><div>TwoThree</div></foreignObject></svg></p>")]
        [InlineData("<ul><li><math><mtext><li>One", "<ul><li><math><mtext><li>One</li></mtext></math></li></ul>")]
        [InlineData("<math><mi><mglyph/>One", "<math><mi><mglyph />One</mi></math>")]
        [InlineData("<p><math><annotation-xml encoding=\"text/html\"><div>One", "<p><math><annotation-xml encoding=\"text/html\"><div>One</div></annotation-xml></math></p>")]
        [InlineData("<math><annotation-xml><p>One", "<math><annotation-xml></annotation-xml></math><p>One</p>")]
        [InlineData("<svg><font>One</font><font color=\"red\">Two</font>", "<svg><font>One</font></svg><font color=\"red\">Two</font>")]
        [InlineData("<svg><circle r=\"1\"/><rect/></svg>", "<svg><circle r=\"1\" /><rect /></svg>")]
        public void Should_read_a_drawing_or_a_formula_as_the_parser_does(string html, string expected)
        {
            // Act — an integration point reads HTML, a breaking tag closes the drawing or the formula, and its elements close written self-closing
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("<p><image src=\"x\">One</image>Two</p>", "<p><img src=\"x\" />OneTwo</p>")]
        [InlineData("<svg><image href=\"x\"/></svg><svg><foreignObject><image src=\"x\">", "<svg><image href=\"x\" /></svg><svg><foreignObject><img src=\"x\" /></foreignObject></svg>")]
        public void Should_build_an_image_tag_in_html_as_an_img_and_keep_a_drawing_s_image_its_own(string html, string expected)
        {
            // Act — the parser builds an image start tag in HTML content as an img, and in a drawing as the drawing's own image
            var result = _sut.Sanitize(html);

            // Assert
            Assert.Equal(expected, result);
        }

        // A host's policy permitting everything it's asked about.
        private sealed class PermittingPolicy : IMarkupPolicy
        {
            public bool Allows(HtmlSubject subject, ReadOnlySpan<char> value, ReadOnlySpan<char> owner, out string? canonicalSpelling)
            {
                canonicalSpelling = null;

                return true;
            }
        }
    }

    // The library's policy, but keeping every style declaration and property as the document spells it.
    private sealed class KeepingStylesPolicy : IMarkupPolicy
    {
        public bool Allows(HtmlSubject subject, ReadOnlySpan<char> value, ReadOnlySpan<char> owner, out string? canonicalSpelling)
        {
            if (subject is HtmlSubject.StyleDeclaration or HtmlSubject.StyleProperty)
            {
                canonicalSpelling = null;

                return true;
            }

            return RichContentMarkupPolicy.Default.Allows(subject, value, owner, out canonicalSpelling);
        }
    }

    public sealed class RoundTrip
    {
        private readonly AllowlistHtmlSanitizer _sut = new();

        // What the composer's built-in plugins write, each with the markup that must come through a save and a reload.
        public static TheoryData<string, string> Constructs { get; } = new()
        {
            { "<p>Plain <strong>bold</strong> <em>italic</em> <u>underlined</u> <s>struck</s> <code>code</code></p>", "<u>underlined</u>" },
            { "<p>2 &lt; 3 &amp;&amp; 4 &gt; 1</p>", "2 &lt; 3 &amp;&amp; 4 &gt; 1" },
            { "<h2>Heading</h2><blockquote><p>Quoted</p></blockquote>", "<blockquote>" },
            { "<ul><li>One</li></ul><ol><li>Two</li></ol>", "<ol><li>Two</li></ol>" },
            { "<p style=\"font-family: Georgia; font-size: 18px; color: rgb(10, 20, 30); background-color: rgb(250, 240, 200)\">Typography</p>", "font-family: Georgia" },
            { "<p dir=\"rtl\" style=\"text-align: center\">Aligned</p>", "dir=\"rtl\"" },
            { "<p><a href=\"https://example.com/\" target=\"_blank\" rel=\"noopener noreferrer\">Link</a> <a name=\"section\"></a></p>", "rel=\"noopener noreferrer\"" },
            { "<figure class=\"forma-composer-image\"><img src=\"https://example.com/a.png\" alt=\"A harbor\"><figcaption>Caption</figcaption></figure>", "<figcaption>Caption</figcaption>" },
            { "<div class=\"forma-composer-video\" data-video-url=\"https://example.com/v.mp4\" data-video-title=\"Launch\" data-autoplay=\"true\"><p><a href=\"https://example.com/v.mp4\" target=\"_blank\" rel=\"noopener noreferrer\">Launch</a></p></div>", "data-video-url=\"https://example.com/v.mp4\"" },
            { "<div class=\"forma-composer-embed\" data-embed-type=\"poll\" data-embed-id=\"42\" data-settings=\"{&quot;open&quot;:true}\">[Embed: poll]</div>", "data-embed-id=\"42\"" },
            { "<table><thead><tr><th>Header</th></tr></thead><tbody><tr><td>Cell</td></tr></tbody></table><hr>", "<th>Header</th>" },
        };

        [Theory]
        [MemberData(nameof(Constructs))]
        public void Should_keep_what_the_composer_writes_through_a_save_and_a_reload(string authored, string kept)
        {
            // Arrange — the composer's own pass, as the author writes
            var drafted = _sut.Sanitize(authored);

            // Act — the save endpoint's pass over what the composer sent
            var saved = _sut.Sanitize(drafted);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(drafted, saved),
                () => Assert.Contains(kept, saved, StringComparison.Ordinal));
        }
    }
}
