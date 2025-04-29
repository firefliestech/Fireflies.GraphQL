using Fireflies.GraphQL.Client.Generator.Schema;
using GraphQLParser.AST;

namespace Fireflies.GraphQL.Client.Generator.Builders;

public class FragmentTypeBuilder(GraphQLFragmentDefinition fragmentDefinition, GraphQLGeneratorContext context) {
    public async Task<string> Build() {
        var fragmentTypeName = fragmentDefinition.FragmentName.Name.StringValue;

        if(!context.RootContext.ShouldGenerateType(fragmentTypeName))
            return fragmentTypeName;

        var fragmentSchemaType = context.GetSchemaType(fragmentDefinition.TypeCondition.Type);
        var subResultTypeBuilder = new SubResultTypeBuilder(fragmentTypeName, fragmentDefinition, null, fragmentSchemaType, context);
        subResultTypeBuilder.OnlyInterface();
        await subResultTypeBuilder.Build();

        foreach(var subSchemaType in fragmentSchemaType.PossibleTypes.Select(x => x.GetOfType(context))) {
            var subTypeName = $"{fragmentTypeName}_{subSchemaType.Name.Capitalize()}";
            var subFragmentBuilder = new SubResultTypeBuilder(subTypeName, fragmentDefinition, fragmentSchemaType, subSchemaType, context);
            subFragmentBuilder.AddInterfaceImplementation($"I{fragmentDefinition.FragmentName.Name.StringValue}");
            subFragmentBuilder.OnlyInterface();
            subFragmentBuilder.ExactTypeConditionRequired();
            await subFragmentBuilder.Build();
        }

        return fragmentTypeName;
    }
}