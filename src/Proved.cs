namespace BoxBox
{
    /// What was measured of each model, for the page that shows it. Written by tools/modelos/achados.py from docs/MODELOS.md and fichas.json: change those, and not this.
    static partial class Proved
    {
        static readonly Sheet[] sheets = {
            new Sheet { Id = "mage-4b", Name = "Mage-VL Cowork 4B", By = "Microsoft", License = "Apache 2.0", Print = "21bed9d46de0", Runs = new int[,] { { 30, 12, 20, 2 }, { 36, 9, 20, 4 }, { 41, 13, 20, 3 }, { 42, 13, 20, 2 }, { 43, 14, 20, 4 }, { 44, 8, 20, 5 }, { 45, 7, 20, 7 }, { 46, 13, 20, 3 }, { 47, 15, 20, 4 }, { 48, 11, 20, 5 } }, Pace = 40 },
            new Sheet { Id = "fara-4b", Name = "Fara 1.5 4B", By = "Microsoft", License = "MIT", Print = "aedd3e6ed707", Runs = new int[,] { { 15, 11, 20, 3 }, { 16, 11, 20, 2 }, { 17, 14, 20, 3 }, { 18, 14, 20, 4 }, { 19, 11, 20, 3 }, { 20, 14, 20, 3 }, { 21, 10, 15, 2 }, { 22, 12, 20, 3 }, { 23, 12, 20, 2 }, { 24, 14, 20, 3 }, { 25, 16, 20, 2 }, { 26, 17, 20, 1 }, { 27, 15, 20, 3 }, { 28, 12, 20, 4 }, { 29, 12, 20, 4 } }, Hit = 10, Aimed = 16 },
            new Sheet { Id = "qwen3.5-4b", Name = "Qwen3.5 4B", By = "Alibaba", License = "Apache 2.0", Print = "217002fa8008", Runs = new int[,] { { 14, 10, 20, 5 } }, Hit = 11, Aimed = 16 },
            new Sheet { Id = "holo-4b", Name = "Holo 3.1 4B", By = "H Company", License = "Apache 2.0", Print = "cfdd26e8e9ee" },
            new Sheet { Id = "guiowl-4b", Name = "GUI-Owl 1.5 4B", By = "Alibaba", License = "MIT", Print = "8e1793b69bb4", Hit = 10, Aimed = 16 },
            new Sheet { Id = "venus-9b", Name = "UI-Venus 2 9B", By = "inclusionAI", License = "Apache 2.0", Print = "1b324bf2842e" },
            new Sheet { Id = "qwen3.5-9b", Name = "Qwen3.5 9B", By = "Alibaba", License = "Apache 2.0", Print = "8fed90306e4f" },
            new Sheet { Id = "flux2-klein-4b", Name = "FLUX.2 klein 4B", By = "Black Forest Labs", License = "Apache 2.0", Print = "0b25d143c846" },
            new Sheet { Id = "qwen3-1.7b", Name = "Qwen3 1.7B", By = "Alibaba", License = "Apache 2.0", Print = "061b54daade0" },
            new Sheet { Id = "ministral-3b", Name = "Ministral 3 3B", By = "Mistral", License = "Apache 2.0", Print = "9ed150d4367e" },
            new Sheet { Id = "granite-3b", Name = "Granite 4.2 3B", By = "IBM", License = "Apache 2.0", Print = "e04066639658" },
            new Sheet { Id = "gemma4-e2b", Name = "Gemma 4 E2B", By = "Google", License = "Apache 2.0", Print = "fa401b55b07e" },
            new Sheet { Id = "gemma4-e4b", Name = "Gemma 4 E4B", By = "Google", License = "Apache 2.0", Print = "676c35070db6" },
            new Sheet { Id = "qwen3-8b", Name = "Qwen3 8B", By = "Alibaba", License = "Apache 2.0", Print = "d98cdcbd03e1" },
            new Sheet { Id = "ministral-8b", Name = "Ministral 3 8B", By = "Mistral", License = "Apache 2.0", Print = "33e7a72cf5e6" },
            new Sheet { Id = "granite-8b", Name = "Granite 4.2 8B", By = "IBM", License = "Apache 2.0", Print = "16a9369d0805" },
            new Sheet { Id = "gemma4-12b", Name = "Gemma 4 12B", By = "Google", License = "Apache 2.0", Print = "93567e57a8fe" },
            new Sheet { Id = "gpt-oss-20b", Name = "gpt-oss 20B", By = "OpenAI", License = "Apache 2.0", Print = "27cd6c432c76" },
        };
        /// The one test that several did with the same 20 requests and the same version of the program: model, finished, said to be finished without being, seconds for each request.
        internal const string SameVersion = "4.5.1", SameDay = "28/12", SameDayEn = "Dec 28"; internal const int SameOf = 20;
        internal static readonly Match[] Same = {
            new Match { Id = "fara-4b", Done = 13, False = 3, Seconds = 26.2 },
            new Match { Id = "qwen3.5-4b", Done = 9, False = 7, Seconds = 25.8 },
            new Match { Id = "holo-4b", Done = 5, False = 4, Seconds = 40.0 },
            new Match { Id = "guiowl-4b", Done = 5, False = 7, Seconds = 31.1 },
            new Match { Id = "mage-4b", Done = 1, False = 5, Seconds = 49.7 },
        };
    }
}
