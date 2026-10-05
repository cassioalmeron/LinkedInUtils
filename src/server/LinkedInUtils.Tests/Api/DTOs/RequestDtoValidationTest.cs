using System.ComponentModel.DataAnnotations;
using LinkedInUtils.Api.DTOs;

namespace LinkedInUtils.Tests.Api.DTOs;

[TestClass]
public class RequestDtoValidationTest
{
    [TestMethod]
    public void RequestDtoValidationTest_A_comment_request_without_text_is_invalid()
    {
        var results = Validate(new CommentRequestDto());

        Assert.HasCount(1, results);
        Assert.Contains(nameof(CommentRequestDto.Text), results[0].MemberNames);
    }

    [TestMethod]
    public void RequestDtoValidationTest_A_comment_request_with_only_text_is_valid_because_tone_and_observations_are_optional()
    {
        var results = Validate(new CommentRequestDto { Text = "A post" });

        Assert.HasCount(0, results);
    }

    [TestMethod]
    public void RequestDtoValidationTest_A_content_request_without_url_is_invalid()
    {
        var results = Validate(new ContentRequestDto());

        Assert.HasCount(1, results);
        Assert.Contains(nameof(ContentRequestDto.Url), results[0].MemberNames);
    }

    [TestMethod]
    public void RequestDtoValidationTest_A_content_request_with_a_url_is_valid()
    {
        var results = Validate(new ContentRequestDto { Url = "https://www.linkedin.com/posts/example" });

        Assert.HasCount(0, results);
    }

    private static List<ValidationResult> Validate(object dto)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true);
        return results;
    }
}
