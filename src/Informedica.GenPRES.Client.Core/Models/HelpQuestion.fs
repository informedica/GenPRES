namespace Informedica.GenPRES.Client.Core.Models

/// A category of the frequently asked questions on the help page.
[<RequireQualifiedAccess>]
type HelpCategory =
    | Account
    | Working
    | Errors
    | Other


/// A frequently asked question with its answer, in one category.
type HelpQuestion =
    {
        /// The category the question belongs to.
        Category: HelpCategory
        /// The question as the user asks it.
        Question: string
        /// The answer to the question.
        Answer: string
    }


/// Creates and filters the frequently asked questions of the help page.
[<RequireQualifiedAccess>]
module HelpQuestion =

    /// Creates a question of a category from its question and its answer.
    let create category question answer =
        {
            Category = category
            Question = question
            Answer = answer
        }


    /// Returns the questions that contain the search text in the question or the answer, ignoring case and the
    /// spaces around the search text, and that belong to the category when one is chosen. A blank search text
    /// matches every question.
    let filter (search: string) category questions =
        let search = search.Trim().ToLowerInvariant()
        let contains (text: string) = text.ToLowerInvariant().Contains search

        questions
        |> List.filter (fun q ->
            category |> Option.forall ((=) q.Category)
            && (contains q.Question || contains q.Answer)
        )
