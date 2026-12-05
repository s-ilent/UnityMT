using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 // Flat PC MFX AST. Indices are one-based (zero = absent), offsets are absolute
 // file positions, and every original packed word remains available. No evaluation.
 [Serializable] public sealed class ShaderAstStatement {
  public int offset,length,headerWord,typeCode,parentIndex,parentPointerSlot=-1;
  public int[] childOffsets,childIndices;
  public int firstToken,tokenCount,variableIndex=-1,attributeType=-1,attributeCount=-1;
  public bool defaultCase; public int caseValue; public string attributeName;
  // Candidate postfix roots, one-based global token indices; no inferred constructor.
  public int[] expressionRoots; public string operandStatus;
 }
 [Serializable] public struct ShaderAstToken {
  public int offset,rawWord,typeCode;
  public int localIndex,recordSlot,memberIndex,operatorCode,argumentCount;
  public string typeName,operatorName,functionTypeName;
  public int firstOperand,operandCount; // zero-based slice in graph.operandTokenIndices; count -1 = unresolved
  // Original SQ packed fields; -1 means not applicable. Numeric codes are not GPU API enums.
  public int classType,dataType,columnCount,rowCount,subscriptCount,subscriptX,subscriptY,subscriptZ,subscriptW;
  public int immediateWordIndex,immediateWordCount,methodCode,intrinsicCode,reservedBits;
  // Declaration-backed type, not a propagated/evaluated expression type.
  // sourceDeclarationKind: 0 absent, 1 local, 2 buffer member, 3 structure member, 4 function return.
  public int sourceDeclarationKind,sourceDeclarationOffset;
  public int sourceClass,sourceData,sourceColumns,sourceRows,sourceElements,sourceStructureSlot;
 }
 [Serializable] public sealed class ShaderAstSourceGraph {
  public int rootOffset,argumentCount,localOffset,immediateOffset,objectOffset,dependencyOffset;
  public int[] immediateWords,objectSlots,dependencySlots;
  public ShaderAstStatement[] statements;
  public ShaderAstToken[] tokens;
  public int[] operandTokenIndices; // one-based token indices, in original stack order
  static readonly string[] StatementNames={"STT_UNDEFINED","STT_BLOCK","STT_DECLARATION","STT_EXPRESSION","STT_IF","STT_WHILE","STT_FOR","STT_DO","STT_SWITCH","STT_CASE","STT_BREAK","STT_RETURN","STT_CONTINUE","STT_DISCARD"};
  static readonly string[] TokenNames={"SQT_UNDEFINED","SQT_VARIABLE","SQT_OPERATOR","SQT_SUBSCRIPT","SQT_IMMEDIATE","SQT_FUNCTION","SQT_MFUNCTION","SQT_INTRINSIC","SQT_CAST","SQT_STRUCTCAST","SQT_CONSTRUCT","SQT_MEMBER","SQT_SYSTEM","SQT_DEFAULTARG","SQT_IMMEDIATECONSTRUCT"};
  // OPERATOR_TYPE, PS4 DWARF DIE 0x26d94052; the PC tokens corroborate these bit fields.
  static string OperatorName(int code){switch(code){
   case 0:return "OP_UNDEFINED";
   case 43:return "OP_ADD";
   case 45:return "OP_SUB";
   case 42:return "OP_MUL";
   case 47:return "OP_DIV";
   case 62:return "OP_GT";
   case 60:return "OP_LT";
   case 38:return "OP_AND";
   case 124:return "OP_OR";
   case 94:return "OP_XOR";
   case 126:return "OP_NOT";
   case 33:return "OP_BOOL_NOT";
   case 46:return "OP_SUBSCRIPT";
   case 44:return "OP_COMMA";
   case 59:return "OP_SEMICOLON";
   case 58:return "OP_COLON";
   case 37:return "OP_MOD";
   case 61:return "OP_SUBSTITUTION";
   case 91:return "OP_ARRAY";
   case 63:return "OP_QUESTION";
   case 123:return "OP_STRUCT";
   case 128:return "OP_DIV_EQ";
   case 129:return "OP_MUL_EQ";
   case 130:return "OP_SUB_EQ";
   case 131:return "OP_ADD_EQ";
   case 132:return "OP_AND_EQ";
   case 133:return "OP_MOD_EQ";
   case 134:return "OP_OR_EQ";
   case 135:return "OP_XOR_EQ";
   case 136:return "OP_EQ";
   case 137:return "OP_NOT_EQ";
   case 138:return "OP_GE";
   case 139:return "OP_LE";
   case 140:return "OP_BOOL_AND";
   case 141:return "OP_BOOL_OR";
   case 142:return "OP_DEC";
   case 143:return "OP_INC";
   case 144:return "OP_PRE_DEC";
   case 145:return "OP_PRE_INC";
   case 146:return "OP_LSHIFT";
   case 147:return "OP_RSHIFT";
   case 148:return "OP_LSHIFT_EQ";
   case 149:return "OP_RSHIFT_EQ";
   case 150:return "OP_SCOPE";
   case 151:return "OP_PLUS";
   case 152:return "OP_MINUS";
   case 153:return "OP_CAST";
   case 154:return "OP_FUNCTION";
   case 155:return "OP_MFUNCTION";
   case 156:return "OP_CONSTRUCT";
   case 157:return "OP_INTRINSIC";
   case 158:return "OP_SELECT";
   default:return null;}}
  static int Word(Bin b,int p)=>unchecked((int)b.U32(p));
  static int Align4(int p)=>checked((p+3)&~3);
  static int[] ReadSlots(Bin b,int p,int n,int recordCount){var result=new int[n];for(int i=0;i<n;i++){int slot=b.U16(p+2*i);Bin.Require(slot>0&&slot<=recordCount,"MFX AST record index");result[i]=slot;}return result;}
  static readonly string[] ClassNames={"CT_UNDEFINED","CT_VOID","CT_SCALAR","CT_VECTOR","CT_MATRIX","CT_STRUCT","CT_OBJECT"};
  static readonly string[] DataNames={"DT_UNDEFINED","DT_FLOAT","DT_HALF","DT_BOOL","DT_INT","DT_UINT","DT_DOUBLE","DT_STRING","DT_VOID"};
  // Original PS4 DWARF enum, PC call/attribute sites corroborate the numeric codes.
  static readonly string[] FunctionTypeNames={"FT_INVALID","FT_USERDEFINE","FT_ABS","FT_ACOS","FT_ALL","FT_ANY","FT_ASFLOAT","FT_ASIN","FT_ASINT","FT_ASUINT","FT_ATAN","FT_ATAN2","FT_CEIL","FT_CLAMP","FT_CLIP","FT_COS","FT_COSH","FT_CROSS","FT_D3DCOLORtoUBYTE4","FT_DDX","FT_DDY","FT_DEGREES","FT_DETERMINANT","FT_DISTANCE","FT_DOT","FT_EXP","FT_EXP2","FT_FACEFORWARD","FT_FLOOR","FT_FMOD","FT_FRAC","FT_FREXP","FT_FWIDTH","FT_GETRENDERTARGETSAMPLECOUNT","FT_GETRENDERTARGETSAMPLEPOSITION","FT_ISFINITE","FT_ISINF","FT_ISNAN","FT_LDEXP","FT_LENGTH","FT_LERP","FT_LIT","FT_LOG","FT_LOG10","FT_LOG2","FT_MAX","FT_MIN","FT_MODF","FT_MUL","FT_NOISE","FT_NORMALIZE","FT_POW","FT_RADIANS","FT_REFLECT","FT_REFRACT","FT_ROUND","FT_RSQRT","FT_SATURATE","FT_SIGN","FT_SIN","FT_SINCOS","FT_SINH","FT_SMOOTHSTEP","FT_SQRT","FT_STEP","FT_TAN","FT_TANH","FT_MIX","FT_MOD","FT_FRACT","FT_DFDX","FT_DFDY","FT_INVERSESQRT","FT_TEX1D","FT_TEX1DBIAS","FT_TEX1DGRAD","FT_TEX1DLOD","FT_TEX1DPROJ","FT_TEX2D","FT_TEX2DBIAS","FT_TEX2DGRAD","FT_TEX2DLOD","FT_TEX2DPROJ","FT_TEX3D","FT_TEX3DBIAS","FT_TEX3DGRAD","FT_TEX3DLOD","FT_TEX3DPROJ","FT_TEXCUBE","FT_TEXCUBEBIAS","FT_TEXCUBEGRAD","FT_TEXCUBELOD","FT_TEXCUBEPROJ","FT_TRANSPOSE","FT_TRUNC","FT_TEXDEPTH2D","FT_SAMPLE","FT_SAMPLE_BIAS","FT_SAMPLE_CMP","FT_SAMPLE_CMP_LEVEL_ZERO","FT_SAMPLE_GRAD","FT_SAMPLE_LEVEL","FT_LOAD","FT_GET_SAMPLE_POSITION","FT_GET_DIMENSIONS","FT_GATHER","FT_CALCULATE_LEVEL_OF_DETAIL","FT_CALCULATE_LEVEL_OF_DETAIL_UNCLAMPED","FT_APPEND","FT_RESTART_STRIP"};
  // Original PS4 DWARF enum, PC call/attribute sites corroborate the numeric codes.
  static readonly string[] AttributeNames={"SAT_UNDEFINED","SAT_UNROLL","SAT_LOOP","SAT_FLATTEN","SAT_BRANCH","SAT_CALL","SAT_FORCECASE","SAT_ISOLATE","SAT_MAXVERTEXCOUNT","SAT_DOMAIN","SAT_PARTITIONING","SAT_OUTPUTTOPOLOGY","SAT_PATCHCONSTANTFUNC","SAT_OUTPUTCONTROLPOINTS","SAT_EARLYDEPTHSTENCIL","SAT_INSTANCE","SAT_MAXTESSFACTOR","SAT_NUMTHREADS"};
  static string EnumName(string[] names,int code)=>code>=0&&code<names.Length?names[code]:code.ToString();
  static int RecordKind(Bin b,int slot,int count){Bin.Require(slot>0&&slot<=count,"MFX AST target slot");return (int)(b.U32(b.I(24+4*(slot-1))+8)&255);}
  static ShaderAstToken Token(Bin b,int p,int localCount,int recordCount,int immediateCount){uint w=b.U32(p);int type=(int)(w&15);Bin.Require(type>0&&type<TokenNames.Length,"MFX AST token kind");var t=new ShaderAstToken{offset=p,rawWord=unchecked((int)w),typeCode=type,typeName=TokenNames[type],localIndex=-1,memberIndex=-1,operatorCode=-1,argumentCount=-1,classType=-1,dataType=-1,columnCount=-1,rowCount=-1,subscriptCount=-1,subscriptX=-1,subscriptY=-1,subscriptZ=-1,subscriptW=-1,immediateWordIndex=-1,immediateWordCount=-1,methodCode=-1,intrinsicCode=-1,reservedBits=-1};
   if(type==1){int slot=(int)(w>>4&65535),index=(int)(w>>20);Bin.Require(slot<=recordCount&&(slot!=0||index<localCount),"MFX AST variable index");t.recordSlot=slot;if(slot==0)t.localIndex=index;else t.memberIndex=index;}
   else if(type==2){t.operatorCode=(int)(w>>16);t.operatorName=OperatorName(t.operatorCode);t.argumentCount=(int)(w>>4&4095);}
   else if(type==11){t.recordSlot=(int)(w>>16);t.memberIndex=(int)(w>>4&4095);Bin.Require(t.recordSlot>0&&t.recordSlot<=recordCount,"MFX AST structure index");}
   // SQ_SUBSCRIPT, SQ_IMMEDIATE, SQ_FUNCTION, SQ_MFUNCTION, SQ_INTRINSIC,
   // SQ_CAST, SQ_STRUCTCAST, SQ_CONSTRUCT: PS4 DWARF bitfields, PC corroboration.
   else if(type==3){t.subscriptCount=(int)(w>>4&15);t.subscriptX=(int)(w>>8&15);t.subscriptY=(int)(w>>12&15);t.subscriptZ=(int)(w>>16&15);t.subscriptW=(int)(w>>20&15);t.columnCount=(int)(w>>24&15);t.rowCount=(int)(w>>28);}
   else if(type==4||type==8){t.classType=(int)(w>>4&15);t.dataType=(int)(w>>8&15);t.columnCount=(int)(w>>12&15);t.rowCount=(int)(w>>16&15);
    if(type==8)t.reservedBits=(int)(w>>20);
    else {t.immediateWordIndex=(int)(w>>20); // Only corroborated 32-bit scalar/vector/matrix classes; other union layouts remain opaque.
     if(t.classType>=2&&t.classType<=4&&(t.dataType==1||t.dataType==4)&&t.columnCount>=1&&t.columnCount<=4&&t.rowCount>=1&&t.rowCount<=4){t.immediateWordCount=t.columnCount*t.rowCount;Bin.Require(t.immediateWordIndex<=immediateCount-t.immediateWordCount,"MFX AST immediate span");}
    }
   }
   else if(type>=5&&type<=7){t.argumentCount=(int)(w>>4&4095);int code=(int)(w>>16);if(type==5){Bin.Require(RecordKind(b,code,recordCount)==2,"MFX AST function target kind");t.recordSlot=code;}else {if(type==6)t.methodCode=code;else t.intrinsicCode=code;t.functionTypeName=code<FunctionTypeNames.Length?FunctionTypeNames[code]:null;}}
   else if(type==9){t.classType=(int)(w>>4&15);t.recordSlot=(int)(w>>8&65535);t.reservedBits=(int)(w>>24);Bin.Require(RecordKind(b,t.recordSlot,recordCount)==8,"MFX AST struct cast target kind");}
   else if(type==10){t.argumentCount=(int)(w>>4&4095);t.classType=(int)(w>>16&15);t.dataType=(int)(w>>20&15);t.columnCount=(int)(w>>24&15);t.rowCount=(int)(w>>28);}
   // Unobserved token families (12–14) stay exact packed words.
   return t;
  }
  internal static ShaderAstSourceGraph Read(Bin b,ShaderPackageRecord r,int recordCount){var f=r.function;int p=r.offset,end=checked(p+r.length);uint a=b.U32(p+24),d=b.U32(p+28);int args=(int)(a&255),locals=(int)(a>>8&4095),immediates=(int)(a>>20),objects=(int)(d&1023),dependencies=(int)(d>>10&511);int l=f.sectionOffsets[0],im=f.sectionOffsets[1],root=f.sectionOffsets[2],obj=f.sectionOffsets[3],dep=f.sectionOffsets[4];
   Bin.Require(args<=locals&&locals==f.descriptors.Length&&l+28L*locals<=im&&im+4L*immediates==obj&&Align4(checked(obj+2*objects))==dep&&Align4(checked(dep+2*dependencies))==root&&root<=end-4,"MFX AST directory framing");
   var g=new ShaderAstSourceGraph{rootOffset=root,argumentCount=args,localOffset=l,immediateOffset=im,objectOffset=obj,dependencyOffset=dep,immediateWords=new int[immediates],objectSlots=ReadSlots(b,obj,objects,recordCount),dependencySlots=ReadSlots(b,dep,dependencies,recordCount)};for(int i=0;i<immediates;i++)g.immediateWords[i]=Word(b,im+4*i);
   // Explicit work stack prevents recursion overflow. Mark every occupied word
   // before pushing edges: aliases, cycles and overlapping frames are rejected.
   var statements=new List<ShaderAstStatement>();var tokens=new List<ShaderAstToken>();var occupied=new bool[(end-root)/4];int covered=0;var work=new Stack<(int offset,int parent,int slot)>();work.Push((root,0,-1));
   while(work.Count>0){var item=work.Pop();int z=item.offset;Bin.Require(z>=root&&z<=end-4&&(z&3)==0,"MFX AST statement pointer");uint w=b.U32(z);int type=(int)(w&15),ptrs=0,words=1,count=0;
    switch(type){case 1:ptrs=(int)(w>>16);break;case 2:case 11:ptrs=1;break;case 3:count=(int)(w>>4);words=checked(1+count);break;case 4:ptrs=3;break;case 5:case 7:case 8:ptrs=2;break;case 6:ptrs=2+(int)(w>>16&255)+(int)(w>>24);break;case 9:words=2;break;case 10:case 12:case 13:break;default:throw new InvalidDataException("MFX AST statement type");}
    words=checked(words+ptrs);Bin.Require(words<=(end-z)/4,"MFX AST statement span");int start=(z-root)/4;for(int i=0;i<words;i++){Bin.Require(!occupied[start+i],"MFX AST cycle, alias or overlap");occupied[start+i]=true;}covered+=words;
    var n=new ShaderAstStatement{offset=z,length=words*4,headerWord=unchecked((int)w),typeCode=type,parentIndex=item.parent,parentPointerSlot=item.slot,childOffsets=new int[ptrs],childIndices=new int[ptrs],firstToken=tokens.Count,tokenCount=count};
    if(type==1||type>=4&&type<=8){n.attributeType=(int)(w>>4&15);n.attributeCount=(int)(w>>8&255);n.attributeName=AttributeNames[n.attributeType];}
    if(type==2){n.variableIndex=(int)(w>>4&16383);Bin.Require(n.variableIndex<locals,"MFX AST declaration index");}
    if(type==9){n.defaultCase=(w>>31)!=0;n.caseValue=Word(b,z+4);}
    int index=statements.Count+1;statements.Add(n);if(item.parent!=0)statements[item.parent-1].childIndices[item.slot]=index;
    for(int i=0;i<count;i++)tokens.Add(Token(b,z+4+4*i,locals,recordCount,immediates));
    for(int i=ptrs-1;i>=0;i--){int child=b.I(z+4+4*i);n.childOffsets[i]=child;if(child!=0){Bin.Require(child>=root&&child<=end-4&&(child&3)==0,"MFX AST child pointer");work.Push((child,index,i));}}
   }
   Bin.Require(statements.Count>0&&statements[0].typeCode==1&&covered==occupied.Length,"MFX AST incomplete body");g.statements=statements.ToArray();g.tokens=tokens.ToArray();g.BuildOperandGraph();return g;
  }
  // Corpus-corroborated postfix shape, not a type checker or execution model.
  // Only observed operators are accepted; unknown encodings fail locally.
  static int OperandArity(ShaderAstToken t){switch(t.typeCode){
   case 1:case 4:return 0;
   case 3:case 8:case 9:case 11:return 1;
   case 5:case 7:case 10:return t.argumentCount;
   case 6:return t.argumentCount+1; // receiver plus encoded arguments
   case 2:
    if(t.operatorCode==123)return t.argumentCount>0?t.argumentCount:-1; // aggregate initializer
    if(t.argumentCount!=0)return -1;
    switch(t.operatorCode){
     case 33:case 143:case 144:case 145:case 151:case 152:return 1;
     case 37:case 38:case 42:case 43:case 45:case 47:case 58:case 60:case 61:case 62:case 63:case 91:case 124:
     case 128:case 129:case 130:case 131:case 136:case 137:case 138:case 139:case 140:case 141:return 2;
     default:return -1;
    }
   default:return -1;
  }}
  static bool IsQuestion(ShaderAstToken t)=>t.typeCode==2&&t.operatorCode==63;
  static bool IsColon(ShaderAstToken t)=>t.typeCode==2&&t.operatorCode==58;
  void BuildOperandGraph(){
   var edges=new List<int>();var stack=new List<int>();
   for(int i=0;i<tokens.Length;i++){tokens[i].firstOperand=0;tokens[i].operandCount=-1;}
   foreach(var st in statements){if(st.typeCode!=3)continue;stack.Clear();int start=edges.Count;string failure=null;
    for(int i=st.firstToken;i<st.firstToken+st.tokenCount;i++){
     var token=tokens[i];int count=OperandArity(token);
     if(count<0||count>stack.Count){failure=count<0?"Unsupported token arity":"Postfix stack underflow";break;}
     int first=stack.Count-count;
     // Preserve the original ? and : nodes, not an invented evaluation order.
     for(int j=0;j<count;j++)if(IsQuestion(tokens[stack[first+j]-1])!=(IsColon(token)&&j==0)){failure="Unpaired conditional token";break;}
     if(failure!=null)break;
     token.firstOperand=edges.Count;token.operandCount=count;tokens[i]=token;
     for(int j=first;j<stack.Count;j++)edges.Add(stack[j]);
     stack.RemoveRange(first,count);stack.Add(i+1);
    }
    if(failure==null){if(stack.Count==0)failure="Empty expression";else foreach(int root in stack)if(IsQuestion(tokens[root-1])){failure="Unpaired conditional root";break;}}
    if(failure!=null){edges.RemoveRange(start,edges.Count-start);for(int i=st.firstToken;i<st.firstToken+st.tokenCount;i++){tokens[i].firstOperand=0;tokens[i].operandCount=-1;}st.expressionRoots=Array.Empty<int>();st.operandStatus=failure;}
    else {st.expressionRoots=stack.ToArray();st.operandStatus="Candidate postfix graph";}
   }
   operandTokenIndices=edges.ToArray();
  }
  static string ChildName(ShaderAstStatement s,int i){switch(s.typeCode){case 1:return "statements["+i+"]";case 2:return "pinitializer";case 11:return "pstatement";case 4:return i==0?"pcondition":i==1?"pthen":"pelse";case 5:case 7:return i==0?"pcondition":"pstatement";case 8:return i==0?"pselector":"pstatement";case 6:if(i==0)return "pcondition";if(i==1)return "pstatement";int initializers=(int)(unchecked((uint)s.headerWord)>>16&255);return i-2<initializers?"initializer["+(i-2)+"]":"iterator["+(i-2-initializers)+"]";default:return "child["+i+"]";}}
  static int Link(SourceTree t,int parent,string label,string kind,int offset,int length,int value,string description){int k=t.Add(parent,label,kind,offset,length,"Decoded",description);t.Nodes[k].integer=value;return k;}
  internal void Tree(SourceTree t,int parent,ShaderPackageRecord[] records,int[] localNodes,ShaderNamedDescriptor[] descriptors,int end){
   int body=t.Add(parent,"Shader AST","shader AST",rootOffset,end-rootOffset,"Framed",statements.Length+" statements; "+tokens.Length+" expression tokens; source only");
   int im=t.Add(parent,"Immediate words","shader immediate table",immediateOffset,immediateWords.Length*4,"Framed","Original 32-bit words, not assumed floats");var immediateNodes=new int[immediateWords.Length];for(int i=0;i<immediateWords.Length;i++)immediateNodes[i]=Link(t,im,"Immediate ["+i+"]","shader immediate",immediateOffset+i*4,4,immediateWords[i],SourceTree.Hex(unchecked((uint)immediateWords[i])));
   AddSlots(t,parent,"Objects",objectOffset,objectSlots,records);AddSlots(t,parent,"Dependencies",dependencyOffset,dependencySlots,records);
   var nodes=new int[statements.Length];var tokenNodes=new int[tokens.Length];var edgeNodes=new List<(int node,int target)>();
   for(int i=0;i<statements.Length;i++){var s=statements[i];string label=StatementNames[s.typeCode];if(s.parentIndex>0)label=ChildName(statements[s.parentIndex-1],s.parentPointerSlot)+": "+label;
    int n=t.Add(s.parentIndex==0?body:nodes[s.parentIndex-1],label,"shader statement",s.offset,s.length,"Framed",SourceTree.Hex(unchecked((uint)s.headerWord)));nodes[i]=n;t.Nodes[n].typeCode=s.typeCode;t.Nodes[n].integer=unchecked((uint)s.headerWord);
    if(s.variableIndex>=0){int k=Link(t,n,"variable: "+descriptors[s.variableIndex].name,"shader local reference",s.offset,4,s.variableIndex,"Local "+s.variableIndex);t.Nodes[k].targetNode=localNodes[s.variableIndex]+1;}
    if(s.attributeType>=0)t.Add(n,"Statement attributes","shader attribute bits",s.offset,4,"Partial","attrtype "+s.attributeType+" "+s.attributeName+"; attrcount "+s.attributeCount);
    if(s.typeCode==9)Link(t,n,s.defaultCase?"Default case":"Case value","shader case value",s.offset+4,4,s.caseValue,s.caseValue.ToString());
    for(int j=0;j<s.childOffsets.Length;j++){int k=Link(t,n,ChildName(s,j),"shader statement pointer",s.offset+4+j*4,4,s.childOffsets[j],s.childOffsets[j]==0?"Absent":SourceTree.Hex((uint)s.childOffsets[j]));if(s.childIndices[j]>0)edgeNodes.Add((k,s.childIndices[j]-1));}
    for(int j=0;j<s.tokenCount;j++){var a=tokens[s.firstToken+j];string value=SourceTree.Hex(unchecked((uint)a.rawWord));if(a.operatorCode>=0)value+="; "+(a.operatorName??"Unresolved operator")+"; arguments "+a.argumentCount;if(a.localIndex>=0)value+="; local "+a.localIndex+" "+descriptors[a.localIndex].name;if(a.recordSlot>0){var record=records[a.recordSlot-1];value+="; "+record.name;if(a.memberIndex>=0)value+="; member/index "+a.memberIndex;if(a.typeCode==11&&record.structure!=null&&a.memberIndex>=0&&a.memberIndex<record.structure.members.Length)value+=" "+record.structure.members[a.memberIndex].descriptor.name;if(a.typeCode==1&&record.typeCode==0&&a.memberIndex>=0&&a.memberIndex<record.members.Length)value+=" "+record.members[a.memberIndex].name;}
     if(a.classType>=0)value+="; "+EnumName(ClassNames,a.classType);if(a.dataType>=0)value+="; "+EnumName(DataNames,a.dataType);if(a.columnCount>=0)value+="; col_num "+a.columnCount+"; row_num "+a.rowCount;
     if(a.subscriptCount>=0)value+="; ss_num "+a.subscriptCount+"; xyzw "+a.subscriptX+","+a.subscriptY+","+a.subscriptZ+","+a.subscriptW;
     if(a.argumentCount>=0&&a.operatorCode<0)value+="; argument_num "+a.argumentCount;if(a.methodCode>=0)value+="; mfunction "+a.methodCode;if(a.intrinsicCode>=0)value+="; intrinsic "+a.intrinsicCode;if(a.functionTypeName!=null)value+=" "+a.functionTypeName;if(a.reservedBits>=0)value+="; reserved "+a.reservedBits;
     if(a.sourceDeclarationKind>0)value+="; declaration @"+SourceTree.Hex((uint)a.sourceDeclarationOffset)+(a.sourceClass>0?"; declared "+EnumName(ClassNames,a.sourceClass)+(a.sourceStructureSlot>0?" "+records[a.sourceStructureSlot-1].name:" "+EnumName(DataNames,a.sourceData)+" "+a.sourceColumns+" x "+a.sourceRows+"; elements "+a.sourceElements):"; unresolved declaration type");
     if(a.immediateWordCount>0)value+="; immediate words ["+a.immediateWordIndex+".."+(a.immediateWordIndex+a.immediateWordCount-1)+"]";
     int k=t.Add(n,"["+j+"] "+a.typeName,"shader expression token",a.offset,4,"Partial",value);tokenNodes[s.firstToken+j]=k;t.Nodes[k].typeCode=a.typeCode;t.Nodes[k].integer=unchecked((uint)a.rawWord);if(a.localIndex>=0)t.Nodes[k].targetNode=localNodes[a.localIndex]+1;else if(a.recordSlot>0)t.Nodes[k].objectId=a.recordSlot;else if(a.immediateWordCount>0)t.Nodes[k].targetNode=immediateNodes[a.immediateWordIndex]+1;
    }
    if(s.typeCode==3&&s.operandStatus!=null){
     int g=t.Add(n,"Expression operand graph","shader operand graph",s.offset,s.length,s.expressionRoots.Length>0?"Partial":"Opaque",s.operandStatus);
     for(int j=0;j<s.expressionRoots.Length;j++){int target=s.expressionRoots[j]-1;int k=Link(t,g,"Root ["+j+"]","shader expression root",tokens[target].offset,4,target+1,tokens[target].typeName);t.Nodes[k].targetNode=tokenNodes[target]+1;}
     for(int j=s.firstToken;j<s.firstToken+s.tokenCount;j++){var a=tokens[j];for(int k=0;k<a.operandCount;k++){int target=operandTokenIndices[a.firstOperand+k]-1;int e=Link(t,tokenNodes[j],"Operand ["+k+"]","shader operand link",a.offset,4,target+1,tokens[target].typeName);t.Nodes[e].targetNode=tokenNodes[target]+1;}}
    }
   }
   foreach(var e in edgeNodes)t.Nodes[e.node].targetNode=nodes[e.target]+1;
  }
  static void AddSlots(SourceTree t,int parent,string label,int offset,int[] slots,ShaderPackageRecord[] records){int a=t.Add(parent,label,"shader record index table",offset,slots.Length*2,"Framed",slots.Length+" original indices");for(int i=0;i<slots.Length;i++){int slot=slots[i];int k=Link(t,a,records[slot-1].name,"shader record index",offset+2*i,2,slot,"Record slot "+slot);t.Nodes[k].objectId=slot;}}
 }
}
