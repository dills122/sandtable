namespace Cna.Core.Legality;

/// <summary>Whether the engine can execute a source-legal option today.</summary>
internal enum OptionSupport
{
    /// <summary>The option is advertised and its submission is accepted.</summary>
    Executable,

    /// <summary>The option is source-legal but not implemented. It is never advertised and never admitted.</summary>
    RuleNotImplemented,
}

/// <summary>The answer of a decision cut to one action id.</summary>
internal enum AdmissionOutcome
{
    /// <summary>The action id is not an option of this cut.</summary>
    NotOffered,

    /// <summary>The action id names a source-legal option the engine does not implement yet.</summary>
    RuleNotImplemented,

    Admitted,
}

/// <summary>One option of one decision cut: its unchanged action id, its support and its typed choice.</summary>
internal sealed class DecisionOption<TChoice>(string actionId, OptionSupport support, TChoice choice)
{
    internal string ActionId { get; } = actionId;
    internal OptionSupport Support { get; } = support;
    internal TChoice Choice { get; } = choice;
}

/// <summary>
/// The single legality predicate of one decision at one head (single-source legality, issue #726).
/// The offer is <see cref="AdvertisedActionIds"/>; validation and replay are
/// <c>Admit</c>, which is the only way to obtain the <see cref="AdmittedOption{TCut,TChoice}"/>
/// an event factory requires. Offer and acceptance therefore read the same option list.
/// </summary>
internal abstract class DecisionCut
{
    internal abstract DecisionKind Kind { get; }

    /// <summary>The authority version this cut was bound at.</summary>
    internal abstract long AuthorityVersion { get; }

    /// <summary>The executable options' action ids, in offer order.</summary>
    internal abstract IReadOnlyList<string> AdvertisedActionIds { get; }
}

/// <summary>
/// Proof that an option came from a decision cut. It has no constructor reachable outside
/// <see cref="Source.Admit"/>, which mints it only for an executable member of the cut's options.
/// </summary>
internal sealed class AdmittedOption<TCut, TChoice> where TCut : DecisionCut<TCut, TChoice>
{
    private AdmittedOption(TCut cut, DecisionOption<TChoice> option)
    {
        Cut = cut;
        Option = option;
    }

    internal TCut Cut { get; }
    internal DecisionOption<TChoice> Option { get; }
    internal string ActionId => Option.ActionId;
    internal TChoice Choice => Option.Choice;

    /// <summary>The base of every decision cut. It is nested here so that it alone can mint the token.</summary>
    internal abstract class Source : DecisionCut
    {
        /// <summary>Every source-legal option, executable or not, in derivation order.</summary>
        internal abstract IReadOnlyList<DecisionOption<TChoice>> Options { get; }

        internal sealed override IReadOnlyList<string> AdvertisedActionIds =>
            [.. Options.Where(option => option.Support == OptionSupport.Executable).Select(option => option.ActionId)];

        /// <summary>The one admission predicate: membership of the offered options plus support.</summary>
        internal Admission<TCut, TChoice> Admit(string actionId)
        {
            ArgumentNullException.ThrowIfNull(actionId);
            return Admit(option => option.ActionId == actionId);
        }

        /// <summary>
        /// Admission by the recorded typed choice, for replay: an accepted event stores the choice,
        /// not the action id. It selects among the same options as <see cref="Admit(string)"/>.
        /// </summary>
        private protected Admission<TCut, TChoice> Admit(Func<DecisionOption<TChoice>, bool> matches)
        {
            if (Options.Where(option => option.Support == OptionSupport.Executable).SingleOrDefault(matches) is { } offered)
                return new(AdmissionOutcome.Admitted, new((TCut)this, offered));
            return new(Options.Any(matches) ? AdmissionOutcome.RuleNotImplemented : AdmissionOutcome.NotOffered, null);
        }
    }
}

/// <summary>A decision cut whose options carry <typeparamref name="TChoice"/>.</summary>
internal abstract class DecisionCut<TCut, TChoice> : AdmittedOption<TCut, TChoice>.Source
    where TCut : DecisionCut<TCut, TChoice>
{
}

/// <summary>The result of <c>Admit</c>. <see cref="Option"/> is set exactly when the outcome is admitted.</summary>
internal readonly struct Admission<TCut, TChoice> where TCut : DecisionCut<TCut, TChoice>
{
    internal Admission(AdmissionOutcome outcome, AdmittedOption<TCut, TChoice>? option)
    {
        Outcome = outcome;
        Option = option;
    }

    internal AdmissionOutcome Outcome { get; }
    internal AdmittedOption<TCut, TChoice>? Option { get; }
}
